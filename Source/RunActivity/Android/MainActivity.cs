// COPYRIGHT 2026 by the Open Rails project.
//
// This file is part of Open Rails.
//
// Open Rails is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// Open Rails is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with Open Rails.  If not, see <http://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;
using ORTS.Common.Platform;
using ORTS.Settings;
using MenuActivity = ORTS.Menu.Activity;
using ExploreActivity = ORTS.Menu.ExploreActivity;
using DefaultExploreActivity = ORTS.Menu.DefaultExploreActivity;
using MenuConsist = ORTS.Menu.Consist;
using MenuFolder = ORTS.Menu.Folder;
using MenuPath = ORTS.Menu.Path;
using MenuRoute = ORTS.Menu.Route;
using AndroidUri = Android.Net.Uri;

using ORTS.Common;
namespace Orts.Droid
{
    /// <summary>
    /// Android entry point and launcher. It replaces the Windows Forms menu: the user picks a
    /// route and an activity (or one of the explore modes) from the content folder, and the
    /// selection is turned into the same argument list that <c>Menu.exe</c> passes to
    /// <c>RunActivity.exe</c>. The actual simulation runs in <see cref="GameActivity"/>.
    /// </summary>
    [Activity(
        Label = "Open Rails",
        MainLauncher = true,
        Exported = true,
        Theme = "@style/MainTheme",
        AlwaysRetainTaskState = true,
        LaunchMode = LaunchMode.SingleTop,
        ScreenOrientation = ScreenOrientation.Landscape,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
    public class MainActivity : Android.App.Activity
    {
        const int ImportFolderRequest = 4107;

        static readonly Color BackgroundColor = Color.Rgb(14, 17, 22);
        static readonly Color CardColor = Color.Rgb(23, 29, 36);
        static readonly Color HeaderColor = Color.Rgb(26, 34, 43);
        static readonly Color FieldColor = Color.Rgb(31, 39, 48);
        static readonly Color BorderColor = Color.Rgb(48, 60, 72);
        static readonly Color AccentColor = Color.Rgb(232, 197, 71);
        static readonly Color TextColor = Color.Rgb(245, 247, 250);
        static readonly Color MutedColor = Color.Rgb(154, 166, 178);
        static readonly Color StartColor = Color.Rgb(46, 125, 91);

        sealed class RouteEntry
        {
            public readonly MenuFolder Folder;
            public readonly MenuRoute Route;

            public RouteEntry(MenuFolder folder, MenuRoute route)
            {
                Folder = folder;
                Route = route;
            }
        }

        sealed class DarkSpinnerAdapter : ArrayAdapter<string>
        {
            readonly MainActivity owner;

            public DarkSpinnerAdapter(MainActivity owner, IEnumerable<string> items)
                : base(owner, Android.Resource.Layout.SimpleSpinnerItem, items.ToArray())
            {
                this.owner = owner;
                SetDropDownViewResource(Android.Resource.Layout.SimpleSpinnerDropDownItem);
            }

            public override View GetView(int position, View convertView, ViewGroup parent)
            {
                var view = base.GetView(position, convertView, parent);
                Style(view, false);
                return view;
            }

            public override View GetDropDownView(int position, View convertView, ViewGroup parent)
            {
                var view = base.GetDropDownView(position, convertView, parent);
                Style(view, true);
                return view;
            }

            void Style(View view, bool dropdown)
            {
                if (view is TextView text)
                {
                    text.SetTextColor(TextColor);
                    text.SetTextSize(Android.Util.ComplexUnitType.Sp, 14f);
                    text.SetPadding(owner.Dp(10), owner.Dp(8), owner.Dp(10), owner.Dp(8));
                    if (dropdown)
                        text.SetBackgroundColor(FieldColor);
                }
            }
        }

        UserSettings settings;

        TextView pathText;
        TextView statusText;
        TextView detailsText;
        TextView routeDetailsText;
        Spinner routeSpinner;
        Spinner activitySpinner;
        LinearLayout exploreSection;
        Spinner pathSpinner;
        Spinner consistSpinner;
        EditText timeEdit;
        Spinner seasonSpinner;
        Spinner weatherSpinner;
        Button importButton;
        Button startButton;
        bool importInProgress;

        readonly List<RouteEntry> routes = new List<RouteEntry>();
        readonly List<MenuActivity> activities = new List<MenuActivity>();
        readonly List<MenuPath> paths = new List<MenuPath>();
        readonly List<MenuConsist> consists = new List<MenuConsist>();

        RouteEntry currentRouteEntry;
        MenuActivity currentActivity;

        bool destroyed;
        bool scanningRoutes;
        int routeGeneration;
        int activityGeneration;
        int exploreGeneration;

        protected override void OnCreate(Bundle savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            // Must be installed before any settings or content path is touched.
            PlatformServices.Current = new AndroidPlatformServices(this);

            var contentRoot = PlatformServices.Current.ContentRoot;
            if (!string.IsNullOrEmpty(contentRoot))
            {
                try
                {
                    Directory.CreateDirectory(contentRoot);
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Error("OpenRails", "Unable to create content folder: " + ex);
                }
            }

            // Copy the bundled Content (shaders, textures, web assets) out of the APK so the
            // existing file based loaders find it under the application directory.
            try
            {
                AndroidAssets.ExtractContent(this);
            }
            catch (Exception ex)
            {
                Android.Util.Log.Error("OpenRails", "Unable to extract bundled content: " + ex);
            }

            try
            {
                settings = new UserSettings(new string[0]);
            }
            catch (Exception ex)
            {
                // The launcher does not depend on persisted settings; a broken or unreadable
                // settings file must not prevent the user from picking a route.
                Android.Util.Log.Error("OpenRails", "Unable to load user settings: " + ex);
            }
            BuildUi();
            ReloadRoutes();
        }

        protected override void OnResume()
        {
            base.OnResume();
            // Returning from the game activity leaves PlatformServices pointing at the finished
            // game activity; reinstall the launcher services so their context stays alive.
            PlatformServices.Current = new AndroidPlatformServices(this);
        }

        protected override void OnDestroy()
        {
            destroyed = true;
            base.OnDestroy();
        }

        void BuildUi()
        {
            var scroll = new ScrollView(this);
            scroll.SetBackgroundColor(BackgroundColor);
            scroll.FillViewport = true;

            var layout = new LinearLayout(this) { Orientation = Orientation.Vertical };
            var pad = Dp(16);
            layout.SetPadding(pad, pad, pad, pad);
            scroll.AddView(layout, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            SetContentView(scroll);

            var header = AddCard(layout, null, HeaderColor);
            var title = AddText(header, "OPEN RAILS", 30f, AccentColor, true, 0, 2);
            title.SetLetterSpacing(0.08f);
            AddText(header, "Android Edition", 14f, TextColor, false, 0, 2);
            AddText(header, "Unofficial GPLv3 port", 11f, MutedColor, false, 0, 0);

            var contentCard = AddCard(layout, "CONTENT");
            pathText = AddText(contentCard, PlatformServices.Current.ContentRoot ?? "", 12f, AccentColor, false, 0, 8);
            pathText.SetTextIsSelectable(true);
            AddText(contentCard, "Import routes, trains, activities or complete addon folders from any folder on the device.", 12f, MutedColor, false, 0, 10);

            importButton = AddButton(contentCard, "Import folder", true);
            importButton.Click += (sender, e) => PickImportFolder();

            var contentButtons = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            AddView(contentCard, contentButtons);
            var rescanButton = AddButton(contentButtons, "Rescan", false, 1f);
            rescanButton.Click += (sender, e) => ReloadRoutes();
            var copyButton = AddButton(contentButtons, "Copy path", false, 1f);
            copyButton.Click += (sender, e) => CopyContentPath();

            statusText = AddText(contentCard, "", 12f, MutedColor, false, 8, 0);

            var routeCard = AddCard(layout, "ROUTE");
            routeSpinner = AddSpinner(routeCard);
            routeSpinner.ItemSelected += (sender, e) =>
            {
                if (e.Position >= 0 && e.Position < routes.Count)
                    SelectRoute(routes[e.Position]);
            };
            routeDetailsText = AddText(routeCard, "", 12f, MutedColor, false, 6, 0);

            var activityCard = AddCard(layout, "ACTIVITY");
            activitySpinner = AddSpinner(activityCard);
            activitySpinner.ItemSelected += (sender, e) =>
            {
                if (e.Position >= 0 && e.Position < activities.Count)
                    SelectActivity(activities[e.Position]);
            };
            detailsText = AddText(activityCard, "", 12f, MutedColor, false, 6, 0);

            exploreSection = AddCard(layout, "EXPLORE OPTIONS");
            exploreSection.Visibility = ViewStates.Gone;

            AddFieldLabel(exploreSection, "Path");
            pathSpinner = AddSpinner(exploreSection);
            pathSpinner.ItemSelected += (sender, e) => UpdateStartEnabled();

            AddFieldLabel(exploreSection, "Consist");
            consistSpinner = AddSpinner(exploreSection);
            consistSpinner.ItemSelected += (sender, e) => UpdateStartEnabled();

            AddFieldLabel(exploreSection, "Start time (hh:mm)");
            timeEdit = new EditText(this) { Text = "12:00" };
            timeEdit.SetTextColor(TextColor);
            timeEdit.SetTextSize(Android.Util.ComplexUnitType.Sp, 15f);
            timeEdit.SetSingleLine(true);
            timeEdit.Background = Rounded(FieldColor, BorderColor, 10);
            timeEdit.SetPadding(Dp(12), Dp(8), Dp(12), Dp(8));
            AddView(exploreSection, timeEdit);

            AddFieldLabel(exploreSection, "Season");
            seasonSpinner = AddSpinner(exploreSection);
            SetSpinnerItems(seasonSpinner, new[] { "Spring", "Summer", "Autumn", "Winter" });
            seasonSpinner.SetSelection(1);

            AddFieldLabel(exploreSection, "Weather");
            weatherSpinner = AddSpinner(exploreSection);
            SetSpinnerItems(weatherSpinner, new[] { "Clear", "Snow", "Rain" });
            weatherSpinner.SetSelection(0);

            startButton = AddButton(layout, "START", true);
            startButton.SetTextSize(Android.Util.ComplexUnitType.Sp, 17f);
            startButton.SetMinimumHeight(Dp(54));
            startButton.Background = Rounded(StartColor, StartColor, 12);
            startButton.SetTextColor(Color.White);
            startButton.Click += (sender, e) => StartSelected();

            var footer = AddText(layout, "Use the system Back button to leave the game and return here.", 11f, MutedColor, false, 12, 0);
            footer.SetGravity(GravityFlags.CenterHorizontal);
        }

        LinearLayout AddCard(LinearLayout parent, string title, Color? fill = null)
        {
            var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
            card.SetPadding(Dp(14), Dp(14), Dp(14), Dp(14));
            card.Background = Rounded(fill ?? CardColor, BorderColor, 14);

            var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, Dp(10), 0, 0);
            parent.AddView(card, lp);

            if (!string.IsNullOrEmpty(title))
            {
                var heading = AddText(card, title, 12f, AccentColor, true, 0, 8);
                heading.SetLetterSpacing(0.12f);
            }

            return card;
        }

        TextView AddText(LinearLayout parent, string text, float sizeSp, Color color, bool bold = false, int topMarginDp = 0, int bottomMarginDp = 0)
        {
            var view = new TextView(this) { Text = text };
            view.SetTextColor(color);
            view.SetTextSize(Android.Util.ComplexUnitType.Sp, sizeSp);
            if (bold)
                view.SetTypeface(Typeface.Default, TypefaceStyle.Bold);

            var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, Dp(topMarginDp), 0, Dp(bottomMarginDp));
            parent.AddView(view, lp);
            return view;
        }

        TextView AddFieldLabel(LinearLayout parent, string text)
        {
            var label = AddText(parent, text, 11f, MutedColor, true, 8, 2);
            label.SetLetterSpacing(0.08f);
            return label;
        }

        Button AddButton(LinearLayout parent, string text, bool primary, float weight = 0f)
        {
            var button = new Button(this) { Text = text };
            button.SetAllCaps(false);
            button.SetTextSize(Android.Util.ComplexUnitType.Sp, 14f);
            button.SetTextColor(primary ? BackgroundColor : TextColor);
            button.SetMinimumHeight(Dp(46));
            button.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
            button.Background = Rounded(primary ? AccentColor : FieldColor, primary ? AccentColor : BorderColor, 10);

            if (weight > 0f)
            {
                var lp = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, weight);
                lp.SetMargins(Dp(4), 0, Dp(4), Dp(8));
                parent.AddView(button, lp);
            }
            else
            {
                AddView(parent, button);
            }

            return button;
        }

        Spinner AddSpinner(LinearLayout parent)
        {
            var spinner = new Spinner(this);
            spinner.Background = Rounded(FieldColor, BorderColor, 10);
            spinner.SetPadding(Dp(10), Dp(4), Dp(10), Dp(4));
            spinner.SetMinimumHeight(Dp(48));

            var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, Dp(2), 0, Dp(6));
            parent.AddView(spinner, lp);
            return spinner;
        }

        GradientDrawable Rounded(Color fill, Color stroke, int radiusDp)
        {
            var drawable = new GradientDrawable();
            drawable.SetColor(fill);
            drawable.SetCornerRadius(Dp(radiusDp));
            drawable.SetStroke(Dp(1), stroke);
            return drawable;
        }

        int Dp(int value)
        {
            return (int)(value * Resources.DisplayMetrics.Density + 0.5f);
        }

        TextView AddLabel(LinearLayout parent, string text, bool heading = false)
        {
            return AddText(parent, text, heading ? 24f : 14f, heading ? AccentColor : TextColor, heading, heading ? 0 : 10, 4);
        }

        void AddView(LinearLayout parent, View view)
        {
            var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, 0, 0, Dp(8));
            parent.AddView(view, lp);
        }

        void SetSpinnerItems(Spinner spinner, IEnumerable<string> items)
        {
            spinner.Adapter = new DarkSpinnerAdapter(this, items);
        }

        void ShowToast(string message)
        {
            Toast.MakeText(this, message, ToastLength.Short).Show();
        }

        void CopyContentPath()
        {
            var path = PlatformServices.Current.ContentRoot ?? "";
            try
            {
                var clipboard = (Android.Content.ClipboardManager)GetSystemService(ClipboardService);
                if (clipboard != null)
                {
                    clipboard.PrimaryClip = ClipData.NewPlainText("Open Rails content path", path);
                    ShowToast("Content path copied.");
                }
            }
            catch (Exception ex)
            {
                ShowToast("Could not copy path: " + ex.Message);
            }
        }

        void PickImportFolder()
        {
            if (importInProgress)
                return;

            var intent = new Intent(Intent.ActionOpenDocumentTree);
            intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantPersistableUriPermission);
            intent.PutExtra("android.content.extra.SHOW_ADVANCED", true);
            StartActivityForResult(intent, ImportFolderRequest);
        }

        protected override void OnActivityResult(int requestCode, Result resultCode, Intent data)
        {
            base.OnActivityResult(requestCode, resultCode, data);

            if (requestCode != ImportFolderRequest || resultCode != Result.Ok || data?.Data == null)
                return;

            var uri = data.Data;
            try
            {
                ContentResolver.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission);
            }
            catch (Exception ex)
            {
                // Not every provider grants persistable access; the copy can still proceed.
                Android.Util.Log.Error("OpenRails", "Unable to persist import permission: " + ex);
            }

            ShowImportModeDialog(uri);
        }

        void ShowImportModeDialog(AndroidUri uri)
        {
            var items = new List<string>
            {
                "Auto-detect (recommended)",
                "Merge into content folder",
                "Install as a new route",
            };
            var modes = new List<ImportMode>
            {
                ImportMode.Auto,
                ImportMode.ContentRoot,
                ImportMode.NewRoute,
            };

            if (currentRouteEntry != null)
            {
                items.Add("Merge into selected route");
                modes.Add(ImportMode.SelectedRoute);
            }

            var selected = 0;
            var builder = new AlertDialog.Builder(this);
            builder.SetTitle("Import folder");
            builder.SetSingleChoiceItems(items.ToArray(), selected, (sender, e) => selected = e.Which);
            builder.SetPositiveButton("Import", (sender, e) =>
            {
                if (selected >= 0 && selected < modes.Count)
                    StartImport(uri, modes[selected]);
            });
            builder.SetNegativeButton("Cancel", (sender, e) => { });
            builder.Show();
        }

        void StartImport(AndroidUri uri, ImportMode mode)
        {
            if (importInProgress)
                return;

            var root = PlatformServices.Current.ContentRoot;
            if (string.IsNullOrEmpty(root))
            {
                ShowToast("The content folder is not available.");
                return;
            }

            var routeFolder = currentRouteEntry != null
                ? System.IO.Path.GetFileName(currentRouteEntry.Route.Path)
                : null;
            var resolver = ContentResolver;

            importInProgress = true;
            if (importButton != null)
                importButton.Enabled = false;
            statusText.Text = "Importing selected folder...";

            Task.Run(() =>
            {
                try
                {
                    var result = ContentImporter.Import(resolver, uri, root, mode, routeFolder, message =>
                    {
                        RunOnUiThread(() =>
                        {
                            if (!destroyed)
                                statusText.Text = message;
                        });
                    });

                    RunOnUiThread(() =>
                    {
                        if (destroyed)
                            return;

                        importInProgress = false;
                        if (importButton != null)
                            importButton.Enabled = true;

                        var message = String.Format(CultureInfo.InvariantCulture, "Imported {0} file(s).", result.Files);
                        statusText.Text = message;
                        ShowToast(message);
                        ReloadRoutes();
                    });
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Error("OpenRails", "Import failed: " + ex);
                    RunOnUiThread(() =>
                    {
                        if (destroyed)
                            return;

                        importInProgress = false;
                        if (importButton != null)
                            importButton.Enabled = true;

                        statusText.Text = "Import failed: " + ex.Message;
                        ShowToast("Import failed: " + ex.Message);
                    });
                }
            });
        }

        void ReloadRoutes()
        {
            if (scanningRoutes)
                return;

            scanningRoutes = true;
            routeGeneration++;
            activityGeneration++;
            exploreGeneration++;
            var generation = routeGeneration;

            routes.Clear();
            activities.Clear();
            paths.Clear();
            consists.Clear();
            currentRouteEntry = null;
            currentActivity = null;
            exploreSection.Visibility = ViewStates.Gone;
            detailsText.Text = "";
            routeDetailsText.Text = "";
            startButton.Enabled = false;
            routeSpinner.Adapter = MakeEmptyAdapter();
            activitySpinner.Adapter = MakeEmptyAdapter();
            pathSpinner.Adapter = MakeEmptyAdapter();
            consistSpinner.Adapter = MakeEmptyAdapter();
            statusText.Text = "Scanning content folder...";

            var root = PlatformServices.Current.ContentRoot ?? "";
            Task.Run(() =>
            {
                var found = new List<RouteEntry>();
                var hasRoutesFolder = false;
                string error = null;
                try
                {
                    if (!string.IsNullOrEmpty(root))
                    {
                        Directory.CreateDirectory(root);
                        hasRoutesFolder = OrtsPath.DirectoryExists(System.IO.Path.Combine(root, "ROUTES"));
                        var folder = new MenuFolder("Device", root);
                        foreach (var route in MenuRoute.GetRoutes(folder))
                            found.Add(new RouteEntry(folder, route));
                    }
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                RunOnUiThread(() =>
                {
                    if (destroyed || generation != routeGeneration)
                        return;
                    ApplyRoutes(found, hasRoutesFolder, error);
                });
            });
        }

        ArrayAdapter<string> MakeEmptyAdapter()
        {
            return new DarkSpinnerAdapter(this, new string[0]);
        }

        void ApplyRoutes(List<RouteEntry> found, bool hasRoutesFolder, string error)
        {
            scanningRoutes = false;
            routes.AddRange(found);
            SetSpinnerItems(routeSpinner, routes.Select(r => r.Route.Name));

            if (error != null)
                statusText.Text = "Error scanning content folder: " + error;
            else if (routes.Count == 0)
            {
                statusText.Text = hasRoutesFolder
                    ? "No routes were found under ROUTES yet. Add route folders there, then tap Rescan."
                    : "No ROUTES or TRAINS folder found here. Copy an MSTS / Open Rails content install into the folder above, then tap Rescan.";
            }
            else
            {
                statusText.Text = String.Format(CultureInfo.InvariantCulture, "Found {0} route(s).", routes.Count);
            }

            if (routes.Count > 0)
            {
                routeSpinner.SetSelection(0);
                SelectRoute(routes[0]);
            }
            else
            {
                SelectRoute(null);
            }
        }

        void SelectRoute(RouteEntry entry)
        {
            if (entry == null)
            {
                currentRouteEntry = null;
                currentActivity = null;
                activities.Clear();
                paths.Clear();
                consists.Clear();
                activitySpinner.Adapter = MakeEmptyAdapter();
                pathSpinner.Adapter = MakeEmptyAdapter();
                consistSpinner.Adapter = MakeEmptyAdapter();
                exploreSection.Visibility = ViewStates.Gone;
                detailsText.Text = "";
                routeDetailsText.Text = "";
                UpdateStartEnabled();
                return;
            }

            if (ReferenceEquals(entry, currentRouteEntry))
                return;

            currentRouteEntry = entry;
            currentActivity = null;
            activities.Clear();
            paths.Clear();
            consists.Clear();
            activitySpinner.Adapter = MakeEmptyAdapter();
            pathSpinner.Adapter = MakeEmptyAdapter();
            consistSpinner.Adapter = MakeEmptyAdapter();
            exploreSection.Visibility = ViewStates.Gone;
            detailsText.Text = "";
            routeDetailsText.Text = String.IsNullOrEmpty(entry.Route.Description)
                ? entry.Route.Name
                : entry.Route.Description;
            UpdateStartEnabled();
            statusText.Text = "Scanning activities...";

            var generation = ++activityGeneration;
            Task.Run(() =>
            {
                var found = new List<MenuActivity>();
                try
                {
                    found = MenuActivity.GetActivities(entry.Folder, entry.Route);
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Error("OpenRails", "Unable to scan activities: " + ex);
                }

                RunOnUiThread(() =>
                {
                    if (destroyed || generation != activityGeneration)
                        return;
                    ApplyActivities(entry, found);
                });
            });
        }

        void ApplyActivities(RouteEntry entry, List<MenuActivity> found)
        {
            if (!ReferenceEquals(entry, currentRouteEntry))
                return;

            activities.AddRange(found);
            SetSpinnerItems(activitySpinner, activities.Select(a => a.Name));
            if (activities.Count > 0)
            {
                activitySpinner.SetSelection(0);
                SelectActivity(activities[0]);
            }
            else
            {
                SelectActivity(null);
                statusText.Text = "No activities found for route '" + entry.Route.Name + "'.";
            }
        }

        void SelectActivity(MenuActivity activity)
        {
            if (ReferenceEquals(activity, currentActivity))
                return;

            currentActivity = activity;
            UpdateStartEnabled();

            var entry = currentRouteEntry;
            if (entry == null || activity == null)
            {
                exploreSection.Visibility = ViewStates.Gone;
                detailsText.Text = "";
                return;
            }

            if (activity is ExploreActivity)
            {
                exploreSection.Visibility = ViewStates.Visible;
                detailsText.Text = activity is DefaultExploreActivity
                    ? "Drive freely along a player path with the consist of your choice."
                    : "Explore the route in activity mode.";
                statusText.Text = "Scanning paths and consists...";
                paths.Clear();
                consists.Clear();
                pathSpinner.Adapter = MakeEmptyAdapter();
                consistSpinner.Adapter = MakeEmptyAdapter();
                UpdateStartEnabled();

                var generation = ++exploreGeneration;
                Task.Run(() =>
                {
                    var foundPaths = new List<MenuPath>();
                    var foundConsists = new List<MenuConsist>();
                    try
                    {
                        foundPaths = MenuPath.GetPaths(entry.Route, false);
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Error("OpenRails", "Unable to scan paths: " + ex);
                    }
                    try
                    {
                        foundConsists = MenuConsist.GetConsists(entry.Folder);
                    }
                    catch (Exception ex)
                    {
                        Android.Util.Log.Error("OpenRails", "Unable to scan consists: " + ex);
                    }

                    RunOnUiThread(() =>
                    {
                        if (destroyed || generation != exploreGeneration)
                            return;
                        if (!ReferenceEquals(entry, currentRouteEntry) || !(currentActivity is ExploreActivity))
                            return;
                        ApplyExploreOptions(foundPaths, foundConsists);
                    });
                });
            }
            else
            {
                exploreSection.Visibility = ViewStates.Gone;
                detailsText.Text = String.IsNullOrEmpty(activity.Description)
                    ? "Activity: " + activity.Name
                    : activity.Name + "\n" + activity.Description;
                statusText.Text = "Ready to start - route: " + entry.Route.Name;
            }
        }

        void ApplyExploreOptions(List<MenuPath> foundPaths, List<MenuConsist> foundConsists)
        {
            paths.AddRange(foundPaths);
            consists.AddRange(foundConsists);
            SetSpinnerItems(pathSpinner, paths.Select(p => p.Name));
            SetSpinnerItems(consistSpinner, consists.Select(c => c.Name));
            if (paths.Count > 0)
                pathSpinner.SetSelection(0);
            if (consists.Count > 0)
                consistSpinner.SetSelection(0);

            if (paths.Count == 0 || consists.Count == 0)
                statusText.Text = "Explore needs a player path (PATHS) and a consist (TRAINS/CONSISTS).";
            else
                statusText.Text = String.Format(CultureInfo.InvariantCulture, "Ready: {0} path(s), {1} consist(s).", paths.Count, consists.Count);

            UpdateStartEnabled();
        }

        MenuPath SelectedPath()
        {
            var index = pathSpinner.SelectedItemPosition;
            return index >= 0 && index < paths.Count ? paths[index] : null;
        }

        MenuConsist SelectedConsist()
        {
            var index = consistSpinner.SelectedItemPosition;
            return index >= 0 && index < consists.Count ? consists[index] : null;
        }

        void UpdateStartEnabled()
        {
            if (startButton == null)
                return;

            if (currentActivity is ExploreActivity)
                startButton.Enabled = SelectedPath() != null && SelectedConsist() != null;
            else
                startButton.Enabled = currentActivity != null;
        }

        static string NormalizeTime(string text)
        {
            if (String.IsNullOrWhiteSpace(text))
                return null;

            var parts = text.Trim().Split(':');
            if (parts.Length < 1 || parts.Length > 3)
                return null;

            var values = new int[3];
            for (var i = 0; i < parts.Length; i++)
            {
                if (!Int32.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out values[i]))
                    return null;
            }

            if (values[0] < 0 || values[0] > 23 || values[1] < 0 || values[1] > 59 || values[2] < 0 || values[2] > 59)
                return null;

            return String.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", values[0], values[1], values[2]);
        }

        void StartSelected()
        {
            var activity = currentActivity;
            if (activity == null)
            {
                ShowToast("Choose an activity first.");
                return;
            }

            var arguments = new List<string> { "-start" };
            if (activity is ExploreActivity)
            {
                var path = SelectedPath();
                var consist = SelectedConsist();
                if (path == null || consist == null)
                {
                    ShowToast("Choose a path and a consist first.");
                    return;
                }

                var time = NormalizeTime(timeEdit.Text);
                if (time == null)
                {
                    ShowToast("Enter the start time as hh:mm (for example 12:00).");
                    return;
                }

                var season = seasonSpinner.SelectedItemPosition;
                if (season < 0 || season > 3)
                    season = 1;
                var weather = weatherSpinner.SelectedItemPosition;
                if (weather < 0 || weather > 2)
                    weather = 0;

                arguments.Add(activity is DefaultExploreActivity ? "-explorer" : "-exploreactivity");
                arguments.Add(path.FilePath);
                arguments.Add(consist.FilePath);
                arguments.Add(time);
                arguments.Add(season.ToString(CultureInfo.InvariantCulture));
                arguments.Add(weather.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                arguments.Add("-activity");
                arguments.Add(activity.FilePath);
            }

            try
            {
                var intent = new Intent(this, typeof(GameActivity));
                intent.PutExtra(GameActivity.ExtraArguments, arguments.ToArray());
                StartActivity(intent);
            }
            catch (Exception ex)
            {
                ShowToast("Unable to start the game: " + ex.Message);
            }
        }
    }
}
