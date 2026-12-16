// COPYRIGHT 2014 by the Open Rails project.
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

using Orts.Simulation;
using ORTS.Common;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace Orts.Common.Scripting
{
    [CallOnThread("Loader")]
    public class ScriptManager
    {
        readonly IDictionary<string, Assembly> Scripts = new Dictionary<string, Assembly>();
        static MetadataReference[] References = CreateReferences();

        /// <summary>
        /// Collects the assemblies the script compiler compiles against. On mobile hosts
        /// assemblies live inside the application package rather than as files on disk, so
        /// this is best effort: without metadata references scripts are skipped with a
        /// diagnostic instead of failing the static initializer of this class.
        /// </summary>
        static MetadataReference[] CreateReferences()
        {
            try
            {
                var trustedAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
                if (string.IsNullOrEmpty(trustedAssemblies))
                    return Array.Empty<MetadataReference>();

                var coreAssemblyPath = typeof(object).Assembly.Location;
                var coreDirectory = string.IsNullOrEmpty(coreAssemblyPath) ? null : Path.GetDirectoryName(coreAssemblyPath);

                var assemblyPaths = trustedAssemblies
                    .Split(Path.PathSeparator)
                    .Where(File.Exists)
                    .Where(path => coreDirectory == null || string.Equals(
                        Path.GetDirectoryName(path),
                        coreDirectory,
                        StringComparison.OrdinalIgnoreCase))
                    .Concat(new[]
                    {
                        typeof(ORTS.Common.ElapsedTime).Assembly.Location,
                        typeof(ORTS.Scripting.Api.Timer).Assembly.Location,
                    })
                    .Where(path => !string.IsNullOrEmpty(path) && File.Exists(path))
                    .Distinct(StringComparer.OrdinalIgnoreCase);

                return assemblyPaths.Select(r => MetadataReference.CreateFromFile(r)).ToArray();
            }
            catch (Exception error)
            {
                Trace.TraceWarning("Unable to initialise script compiler references: {0}", error.Message);
                return Array.Empty<MetadataReference>();
            }
        }
        static CSharpCompilationOptions CompilationOptions = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            optimizationLevel: Debugger.IsAttached ? OptimizationLevel.Debug : OptimizationLevel.Release);

        [CallOnThread("Loader")]
        internal ScriptManager()
        {
        }

        public object Load(string[] pathArray, string name, string nameSpace = "ORTS.Scripting.Script")
        {
            if (Thread.CurrentThread.Name != "Loader Process")
                Trace.TraceError("ScriptManager.Load incorrectly called by {0}; must be Loader Process or crashes will occur.", Thread.CurrentThread.Name);

            if (pathArray == null || pathArray.Length == 0 || name == null || name == "")
                return null;

            if (Path.GetExtension(name).ToLower() != ".cs")
                name += ".cs";

            var path = ORTSPaths.GetFileFromFolders(pathArray, name);

            if (path == null || path == "")
                return null;

            var scriptFilePath = OrtsPath.Resolve(path);
            path = path.ToLowerInvariant();

            var type = String.Format("{0}.{1}", nameSpace, Path.GetFileNameWithoutExtension(path).Replace('-', '_'));

            if (!Scripts.ContainsKey(path))
                Scripts[path] = CompileScript(new string[] { scriptFilePath });
            return Scripts[path]?.CreateInstance(type, true);
        }

        private static Assembly CompileScript(string[] path)
        {
            var scriptPath = path.Length > 1 ? Path.GetDirectoryName(path[0]) : path[0];
            var scriptName = Path.GetFileName(scriptPath);
            var symbolsName = Path.ChangeExtension(scriptName, "pdb");
            try
            {
                var syntaxTrees = path.Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(OrtsPath.Resolve(file)), null, file, Encoding.UTF8));
                var compilation = CSharpCompilation.Create(
                    scriptName,
                    syntaxTrees,
                    References,
                    CompilationOptions);

                var emitOptions = new EmitOptions(
                    debugInformationFormat: DebugInformationFormat.PortablePdb,
                    pdbFilePath: symbolsName);

                var assemblyStream = new MemoryStream();
                var symbolsStream = new MemoryStream();

                var result = compilation.Emit(
                    assemblyStream,
                    symbolsStream,
                    options: emitOptions);

                if (result.Success)
                {
                    assemblyStream.Seek(0, SeekOrigin.Begin);
                    symbolsStream.Seek(0, SeekOrigin.Begin);

                    var script = Assembly.Load(assemblyStream.ToArray(), symbolsStream.ToArray());
                    // in netcore:
                    //var script = AssemblyLoadContext.Default.LoadFromStream(ms);
                    if (script == null)
                        Trace.TraceWarning($"Script {scriptPath} could not be loaded into the process.");
                    return script;
                }
                else
                {
                    var errors = result.Diagnostics.Where(diagnostic => diagnostic.IsWarningAsError || diagnostic.Severity == DiagnosticSeverity.Error);

                    var errorString = new StringBuilder();
                    errorString.AppendFormat("Skipped script {0} with error:", scriptPath);
                    errorString.Append(Environment.NewLine);
                    foreach (var error in errors)
                    {
                        var textSpan = error.Location.SourceSpan;
                        var fileName = Path.GetFileName(error.Location.SourceTree.FilePath);
                        var lineSpan = error.Location.SourceTree.GetLineSpan(textSpan);
                        var line = lineSpan.StartLinePosition.Line + 1;
                        var column = lineSpan.StartLinePosition.Character + 1;
                        errorString.AppendFormat("\t{0}: {1}, ", error.Id, error.GetMessage());
                        if (path.Length > 1) errorString.AppendFormat("file: {0}, ", fileName);
                        errorString.AppendFormat("line: {0}, column: {1}", line, column);
                        errorString.Append(Environment.NewLine);
                    }

                    Trace.TraceWarning(errorString.ToString());
                    return null;
                }
            }
            catch (InvalidDataException error)
            {
                Trace.TraceWarning("Skipped script {0} with error: {1}", scriptPath, error.Message);
                return null;
            }
            catch (Exception error)
            {
                if (OrtsPath.FileExists(scriptPath) || OrtsPath.DirectoryExists(scriptPath))
                    Trace.WriteLine(new FileLoadException(scriptPath, error));
                else
                    Trace.TraceWarning("Ignored missing script {0}", scriptPath);
                return null;
            }
        }

        public Assembly LoadFolder(string path)
        {
            
            if (Thread.CurrentThread.Name != "Loader Process")
                Trace.TraceError("ScriptManager.Load incorrectly called by {0}; must be Loader Process or crashes will occur.", Thread.CurrentThread.Name);

            if (path == null || path == "")
                return null;

            if (!OrtsPath.DirectoryExists(path)) return null;

            var files = OrtsPath.GetFiles(path, "*.cs");

            if (files == null || files.Length == 0) return null;

            if (!Scripts.ContainsKey(path))
            {
                var assembly = CompileScript(files);
                if (assembly == null)
                    return null;

                Scripts[path] = assembly;
            }
            return Scripts[path];
        }

        [CallOnThread("Updater")]
        public string GetStatus()
        {
            return String.Format("{0:F0} scripts", Scripts.Keys.Count);
        }
    }
}
