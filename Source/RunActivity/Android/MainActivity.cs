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

        UserSettings settings;

        TextView pathText;
        TextView statusText;
        TextView detailsText;
        Spinner routeSpinner;
        Spinner activitySpinner;
        LinearLayout exploreSection;
        Spinner pathSpinner;
        Spinner consistSpinner;
        EditText timeEdit;
        Spinner seasonSpinner;
        Spinner weatherSpinner;
        Button startButton;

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
            scroll.SetBackgroundColor(Color.Rgb(18, 22, 26));

            var layout = new LinearLayout(this);
            layout.Orientation = Orientation.Vertical;
            var pad = Dp(16);
            layout.SetPadding(pad, pad, pad, pad);
            scroll.AddView(layout, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            SetContentView(scroll);

            AddLabel(layout, "Open Rails", true);

            AddLabel(layout, "Content folder (copy your MSTS / Open Rails content here; visible in your file manager under Android/media):");
            pathText = AddLabel(layout, PlatformServices.Current.ContentRoot ?? "");
            pathText.SetTextColor(Color.Rgb(235, 225, 140));

            var buttonRow = new LinearLayout(this);
            buttonRow.Orientation = Orientation.Horizontal;
            AddView(layout, buttonRow);

            var copyButton = new Button(this) { Text = "Copy path" };
            copyButton.Click += (sender, e) => CopyContentPath();
            buttonRow.AddView(copyButton, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

            var rescanButton = new Button(this) { Text = "Rescan" };
            rescanButton.Click += (sender, e) => ReloadRoutes();
            buttonRow.AddView(rescanButton, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

            statusText = AddLabel(layout, "");
            statusText.SetTextColor(Color.Rgb(180, 186, 192));

            AddLabel(layout, "Route:");
            routeSpinner = new Spinner(this);
            AddView(layout, routeSpinner);
            routeSpinner.ItemSelected += (sender, e) =>
            {
                if (e.Position >= 0 && e.Position < routes.Count)
                    SelectRoute(routes[e.Position]);
            };

            AddLabel(layout, "Activity / explore mode:");
            activitySpinner = new Spinner(this);
            AddView(layout, activitySpinner);
            activitySpinner.ItemSelected += (sender, e) =>
            {
                if (e.Position >= 0 && e.Position < activities.Count)
                    SelectActivity(activities[e.Position]);
            };

            detailsText = AddLabel(layout, "");
            detailsText.SetTextColor(Color.Rgb(180, 186, 192));

            exploreSection = new LinearLayout(this);
            exploreSection.Orientation = Orientation.Vertical;
            AddView(layout, exploreSection);
            exploreSection.Visibility = ViewStates.Gone;

            AddLabel(exploreSection, "Path:");
            pathSpinner = new Spinner(this);
            AddView(exploreSection, pathSpinner);
            pathSpinner.ItemSelected += (sender, e) => UpdateStartEnabled();

            AddLabel(exploreSection, "Consist:");
            consistSpinner = new Spinner(this);
            AddView(exploreSection, consistSpinner);
            consistSpinner.ItemSelected += (sender, e) => UpdateStartEnabled();

            AddLabel(exploreSection, "Start time (hh:mm):");
            timeEdit = new EditText(this);
            timeEdit.Text = "12:00";
            timeEdit.SetTextColor(Color.White);
            AddView(exploreSection, timeEdit);

            AddLabel(exploreSection, "Season:");
            seasonSpinner = new Spinner(this);
            AddView(exploreSection, seasonSpinner);
            SetSpinnerItems(seasonSpinner, new[] { "Spring", "Summer", "Autumn", "Winter" });
            seasonSpinner.SetSelection(1);

            AddLabel(exploreSection, "Weather:");
            weatherSpinner = new Spinner(this);
            AddView(exploreSection, weatherSpinner);
            SetSpinnerItems(weatherSpinner, new[] { "Clear", "Snow", "Rain" });
            weatherSpinner.SetSelection(0);

            startButton = new Button(this) { Text = "Start" };
            startButton.Enabled = false;
            AddView(layout, startButton);
            startButton.Click += (sender, e) => StartSelected();

            AddLabel(layout, "Use the system Back button to leave the game and return here.");
        }

        int Dp(int value)
        {
            return (int)(value * Resources.DisplayMetrics.Density + 0.5f);
        }

        TextView AddLabel(LinearLayout parent, string text, bool heading = false)
        {
            var label = new TextView(this);
            label.Text = text;
            label.SetTextColor(heading ? Color.Rgb(235, 225, 140) : Color.White);
            if (heading)
                label.SetTextSize(Android.Util.ComplexUnitType.Sp, 24f);
            var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, Dp(heading ? 0 : 10), 0, Dp(4));
            parent.AddView(label, lp);
            return label;
        }

        void AddView(LinearLayout parent, View view)
        {
            var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, 0, 0, Dp(8));
            parent.AddView(view, lp);
        }

        void SetSpinnerItems(Spinner spinner, IEnumerable<string> items)
        {
            var adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerItem, items.ToArray());
            adapter.SetDropDownViewResource(Android.Resource.Layout.SimpleSpinnerDropDownItem);
            spinner.Adapter = adapter;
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
            return new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerItem, new string[0]);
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
                    : activity.Description;
                statusText.Text = "Route: " + entry.Route.Name + " - ready.";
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
