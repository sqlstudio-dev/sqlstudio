using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

internal static class Program
{
    private const uint Success = 0;
    private const uint InstallFailure = 1603;
    private const uint IgnoreMachineState = 1;
    private const uint UnchangedReferenceCount = 2;
    private static readonly string[] ExportNames =
        ["PrecompilePythonFiles", "DeleteFolders", "DeleteFilesWildcard", "DeletePycacheFolders"];
    private static string artifactsRoot = "";
    private static string runRoot = "";
    private static string distribution = "";
    private static readonly Dictionary<string, NativeAction> exports = new();

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint NativeAction(uint session);

    private static int Main(string[] args)
    {
        uint session = 0;
        nint module = 0;
        uint previousUi = MsiSetInternalUI(2, 0); // INSTALLUILEVEL_NONE: never open installer dialogs.
        try
        {
            if (args.Length is < 3 or > 4)
                throw new ArgumentException("Usage: InstallerCompatibilityTests <native MySQLCA.dll> <full MSI> <staged distribution directory> [native-action probe MSI]");
            if (!OperatingSystem.IsWindows() || !Environment.Is64BitProcess || Environment.Version.Major != 10)
                throw new PlatformNotSupportedException("Run this test with the x64 .NET 10 runtime on Windows.");

            string dll = RequireFile(args[0]);
            string msi = RequireFile(args[1]);
            distribution = Path.GetFullPath(args[2]);
            RequireFile(Path.Combine(distribution, "python.exe"));
            artifactsRoot = Path.GetFullPath(Path.Combine(FindRepositoryRoot(), "artifacts", "net10-installer-tests"));
            runRoot = Path.GetFullPath(Path.Combine(artifactsRoot, "run-" + Guid.NewGuid().ToString("N")));
            RequireWithin(runRoot, artifactsRoot);
            Directory.CreateDirectory(runRoot);

            Check(MsiOpenPackageExW(msi, IgnoreMachineState, out session), Success, "Open MSI without installing");
            VerifyEmbeddedNativeLibrary(session, dll);
            module = NativeLibrary.Load(dll);
            LoadExports(module);
            Console.WriteLine("PASS: four native MSI exports found.");

            foreach (string name in ExportNames)
                Check(exports[name](0), InstallFailure, name + " rejects MSIHANDLE=0");
            RunInvalidInputTests((name, data) => InvokeExport(session, name, data));
            RunBehaviorTests("direct", (name, data) => InvokeExport(session, name, data));

            // A successful callback must pin the AOT module. Free only our own
            // LoadLibrary reference, then query by its full name (not address).
            NativeLibrary.Free(module);
            module = 0;
            if (!GetModuleHandleExW(UnchangedReferenceCount, dll, out nint pinned) || pinned == 0)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "AOT module did not remain loaded after NativeLibrary.Free.");
            module = NativeLibrary.Load(dll);
            if (module != pinned) throw new Exception("Reload did not return the pinned native module.");
            LoadExports(module);
            Check(InvokeExport(session, "DeletePycacheFolders", ""), InstallFailure, "Callback after free/reload");
            Console.WriteLine("PASS: pinned NativeAOT module survives Free/Load and another callback.");

            if (args.Length == 4)
            {
                // MSI permits only one current installation session per process.
                Check(MsiCloseHandle(session), Success, "Close direct-test MSI session");
                session = 0;
                uint probeSession = 0;
                try
                {
                    // This opens a session and invokes only the named immediate
                    // actions. INSTALL, product registration and the execute
                    // sequence are never invoked by this runner.
                    Check(MsiOpenPackageExW(RequireFile(args[3]), 0, out probeSession), Success, "Open native-action probe MSI");
                    RunBehaviorTests("msi-engine", (name, data) =>
                    {
                        Check(MsiSetPropertyW(probeSession, "CustomActionData", data), Success, "Set probe CustomActionData");
                        return MsiDoActionW(probeSession, name);
                    });
                    Console.WriteLine("PASS: Windows Installer loads and calls all four exports without installing a product.");
                }
                finally { if (probeSession != 0) MsiCloseHandle(probeSession); }
            }
            DeleteFixtureTree(runRoot);
            Console.WriteLine("PASS: NativeAOT installer actions, bounded cleanup, Unicode/comma paths and Python bytecode.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            if (module != 0) NativeLibrary.Free(module);
            if (session != 0) MsiCloseHandle(session);
            MsiSetInternalUI(previousUi, 0);
            if (runRoot.Length != 0 && Directory.Exists(runRoot))
            {
                try { DeleteFixtureTree(runRoot); }
                catch (Exception exception) { Console.Error.WriteLine("Fixture cleanup failed: " + exception.Message); }
            }
        }
    }

    private static void LoadExports(nint module)
    {
        exports.Clear();
        foreach (string name in ExportNames)
            exports.Add(name, Marshal.GetDelegateForFunctionPointer<NativeAction>(NativeLibrary.GetExport(module, name)));
    }

    private static void VerifyEmbeddedNativeLibrary(uint session, string dll)
    {
        uint database = MsiGetActiveDatabase(session);
        uint view = 0;
        uint record = 0;
        try
        {
            Assert(database != 0, "MSI session has no active database.");
            Check(MsiDatabaseOpenViewW(database, "SELECT `Data` FROM `Binary` WHERE `Name`='MySQLCA'", out view), Success, "Query MySQLCA binary");
            Check(MsiViewExecute(view, 0), Success, "Execute binary query");
            Check(MsiViewFetch(view, out record), Success, "Fetch MySQLCA binary");
            uint size = MsiRecordDataSize(record, 1);
            Assert(size == new FileInfo(dll).Length, "MSI MySQLCA binary length does not match the published native DLL.");
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[32768];
            long total = 0;
            while (true)
            {
                uint count = (uint)buffer.Length;
                Check(MsiRecordReadStream(record, 1, buffer, ref count), Success, "Read embedded MySQLCA binary");
                if (count == 0) break;
                hash.AppendData(buffer, 0, checked((int)count));
                total += count;
            }
            Assert(total == size && CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(), SHA256.HashData(File.ReadAllBytes(dll))),
                "MSI Binary(MySQLCA) is not the supplied NativeAOT DLL.");
            Console.WriteLine($"PASS: MSI embeds the exact NativeAOT DLL ({size} bytes, SHA-256 verified).");
        }
        finally
        {
            if (record != 0) MsiCloseHandle(record);
            if (view != 0) MsiCloseHandle(view);
            if (database != 0) MsiCloseHandle(database);
        }
    }

    private static uint InvokeExport(uint session, string name, string data)
    {
        Check(MsiSetPropertyW(session, "CustomActionData", data), Success, "Set CustomActionData");
        return exports[name](session);
    }

    private static void RunInvalidInputTests(Func<string, string, uint> invoke)
    {
        // Never pass an existing system volume to a destructive callback, even
        // as a negative test: use a currently unassigned drive root instead.
        string unusedRoot = Enumerable.Range('D', 'Z' - 'D' + 1).Select(c => ((char)c) + @":\")
            .Reverse().First(root => !DriveInfo.GetDrives().Any(drive => string.Equals(drive.Name, root, StringComparison.OrdinalIgnoreCase)));
        foreach (string name in ExportNames)
        {
            Check(invoke(name, ""), InstallFailure, name + " rejects empty data");
            string rootData = name == "DeleteFilesWildcard" ? unusedRoot + ",*.pyc" : unusedRoot;
            Check(invoke(name, rootData), InstallFailure, name + " rejects a volume root");
            string relativeData = name == "DeleteFilesWildcard" ? "relative-folder,*.pyc" : "relative-folder";
            Check(invoke(name, relativeData), InstallFailure, name + " rejects a relative path");
        }
        Console.WriteLine("PASS: empty, root and relative paths rejected through the native ABI.");
    }

    private static void RunBehaviorTests(string suite, Func<string, string, uint> invoke)
    {
        string root = Fixture(suite, "Zażółć, with space 名");
        Directory.CreateDirectory(root);

        string folders = Fixture(suite, "Zażółć, with space 名", "folders");
        Directory.CreateDirectory(Path.Combine(folders, "target", "nested"));
        File.WriteAllText(Path.Combine(folders, "keep.txt"), "preserve parent");
        File.WriteAllText(Path.Combine(folders, "target", "nested", "remove.txt"), "remove");
        Check(invoke("DeleteFolders", Path.Combine(folders, "target")), Success, "Recursive folder cleanup");
        Assert(!Directory.Exists(Path.Combine(folders, "target")) && File.Exists(Path.Combine(folders, "keep.txt")), "DeleteFolders changed unrelated data.");

        string emptyParent = Fixture(suite, "Zażółć, with space 名", "empty-parent");
        Directory.CreateDirectory(Path.Combine(emptyParent, "target"));
        File.WriteAllText(Path.Combine(emptyParent, "target", "remove.txt"), "remove");
        Check(invoke("DeleteFolders", Path.Combine(emptyParent, "target")), Success, "Empty parent cleanup");
        Assert(!Directory.Exists(emptyParent), "DeleteFolders did not remove the now-empty parent.");

        string wildcard = Fixture(suite, "Zażółć, with space 名", "wildcard");
        Directory.CreateDirectory(Path.Combine(wildcard, "nested"));
        foreach (string name in new[] { "remove.pyc", "żółć.pyc", "keep.py", "keep.txt", @"nested\keep.pyc" })
            File.WriteAllText(Path.Combine(wildcard, name), "fixture");
        Check(invoke("DeleteFilesWildcard", wildcard + ",*.pyc"), Success, "Wildcard cleanup with a comma in the directory");
        Assert(!File.Exists(Path.Combine(wildcard, "remove.pyc")) && !File.Exists(Path.Combine(wildcard, "żółć.pyc")), "Matching .pyc files remain.");
        Assert(new[] { "keep.py", "keep.txt", @"nested\keep.pyc" }.All(name => File.Exists(Path.Combine(wildcard, name))), "Wildcard cleanup removed a nonmatching or nested file.");

        string caches = Fixture(suite, "Zażółć, with space 名", "caches");
        foreach (string relative in new[] { "__pycache__", @"a\__pycache__", @"a\b\__pycache__" })
        {
            string directory = Path.Combine(caches, relative);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "remove.pyc"), "cache");
        }
        File.WriteAllText(Path.Combine(caches, "keep.py"), "answer = 42\n");
        Check(invoke("DeletePycacheFolders", caches), Success, "Nested __pycache__ cleanup");
        Assert(!Directory.EnumerateDirectories(caches, "__pycache__", SearchOption.AllDirectories).Any(), "Nested __pycache__ folders remain.");
        Assert(File.Exists(Path.Combine(caches, "keep.py")), "Cache cleanup removed a Python source.");

        TestPythonCompilation(suite, invoke);
        Console.WriteLine("PASS: " + suite + " filesystem actions with spaces, Unicode and commas.");
    }

    private static void TestPythonCompilation(string suite, Func<string, string, uint> invoke)
    {
        string root = Fixture(suite, "Python, Zażółć 名");
        Directory.CreateDirectory(Path.Combine(root, "python"));
        File.Copy(Path.Combine(distribution, "python.exe"), Path.Combine(root, "python.exe"));
        foreach (string file in Directory.EnumerateFiles(distribution, "python*.dll", SearchOption.TopDirectoryOnly))
            File.Copy(file, Path.Combine(root, Path.GetFileName(file)));
        File.WriteAllText(Path.Combine(root, "probe_żółć.py"), "answer = 42\n");
        string sourceHome = Path.Combine(distribution, "python");
        Assert(Directory.Exists(Path.Combine(sourceHome, "lib")), "The staged distribution has no Python standard library.");
        // The production CA deliberately sets PYTHONHOME to root/python. Copy
        // the staged runtime into this fixture rather than importing or writing
        // through a junction into the real application distribution.
        CopyPythonRuntime(Path.Combine(sourceHome, "lib"), Path.Combine(root, "python", "lib"));
        if (Directory.Exists(Path.Combine(sourceHome, "DLLs")))
            CopyPythonRuntime(Path.Combine(sourceHome, "DLLs"), Path.Combine(root, "python", "DLLs"));
        string[] names = ["PYTHONHOME", "PYTHONDONTWRITEBYTECODE", "PYTHONPYCACHEPREFIX", "PYTHONPATH", "PATH"];
        string?[] old = names.Select(Environment.GetEnvironmentVariable).ToArray();
        try
        {
            Environment.SetEnvironmentVariable("PYTHONHOME", Path.Combine(root, "python"));
            Environment.SetEnvironmentVariable("PYTHONDONTWRITEBYTECODE", "1");
            Environment.SetEnvironmentVariable("PYTHONPYCACHEPREFIX", null);
            Environment.SetEnvironmentVariable("PYTHONPATH", null);
            Environment.SetEnvironmentVariable("PATH", distribution + Path.PathSeparator + old[4]);
            Check(invoke("PrecompilePythonFiles", root), Success, "Compile fixture Python source");
            Assert(Directory.EnumerateFiles(root, "probe_żółć*.pyc", SearchOption.AllDirectories).Any(), "Python compileall did not produce bytecode in the fixture.");
            File.WriteAllText(Path.Combine(root, "syntax_error.py"), "def invalid(\n");
            Check(invoke("PrecompilePythonFiles", root), InstallFailure, "Python compile failure propagates through the native ABI");
        }
        finally
        {
            for (int index = 0; index < names.Length; index++) Environment.SetEnvironmentVariable(names[index], old[index]);
        }
    }

    private static void CopyPythonRuntime(string source, string destination)
    {
        RequireWithin(destination, runRoot);
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Refusing to follow a Python runtime reparse point: " + source);
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.EnumerateFiles(source))
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 || file.EndsWith(".pyc", StringComparison.OrdinalIgnoreCase)) continue;
            string target = Path.GetFullPath(Path.Combine(destination, Path.GetFileName(file)));
            RequireWithin(target, runRoot);
            File.Copy(file, target);
        }
        foreach (string child in Directory.EnumerateDirectories(source))
        {
            string name = Path.GetFileName(child);
            // CPython's test fixtures intentionally contain invalid Python.
            // They, caches and third-party packages are not runtime inputs.
            if (new[] { "__pycache__", "test", "tests", "site-packages" }.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
            CopyPythonRuntime(child, Path.Combine(destination, name));
        }
    }

    private static string Fixture(params string[] parts)
    {
        string path = Path.GetFullPath(parts.Aggregate(runRoot, Path.Combine));
        RequireWithin(path, runRoot);
        return path;
    }

    private static void RequireWithin(string path, string parent)
    {
        string full = Path.GetFullPath(path);
        string prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent)) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Fixture path escapes its approved directory: " + full);
    }

    private static void DeleteFixtureTree(string path)
    {
        RequireWithin(path, artifactsRoot);
        if (!string.Equals(path, runRoot, StringComparison.OrdinalIgnoreCase)) RequireWithin(path, runRoot);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Refusing to traverse a fixture reparse point: " + path);
        foreach (string file in Directory.EnumerateFiles(path))
        {
            RequireWithin(file, runRoot);
            File.Delete(file);
        }
        foreach (string child in Directory.EnumerateDirectories(path)) DeleteFixtureTree(child);
        Directory.Delete(path);
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "build", "msi", "MySQLCA", "MySQLCA.csproj"))) return directory.FullName;
        throw new DirectoryNotFoundException("Cannot locate the repository root from the runner output.");
    }

    private static string RequireFile(string path)
    {
        string full = Path.GetFullPath(path);
        if (!File.Exists(full)) throw new FileNotFoundException("Required test input is missing.", full);
        return full;
    }

    private static void Check(uint actual, uint expected, string operation)
    {
        if (actual != expected) throw new InvalidOperationException(operation + $": expected {expected}, received {actual}.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint MsiOpenPackageExW(string packagePath, uint options, out uint session);
    [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint MsiSetPropertyW(uint session, string name, string value);
    [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint MsiDoActionW(uint session, string name);
    [DllImport("msi.dll", ExactSpelling = true)]
    private static extern uint MsiCloseHandle(uint handle);
    [DllImport("msi.dll", ExactSpelling = true)]
    private static extern uint MsiSetInternalUI(uint level, nint ownerWindow);
    [DllImport("msi.dll", ExactSpelling = true)]
    private static extern uint MsiGetActiveDatabase(uint session);
    [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint MsiDatabaseOpenViewW(uint database, string query, out uint view);
    [DllImport("msi.dll", ExactSpelling = true)]
    private static extern uint MsiViewExecute(uint view, uint record);
    [DllImport("msi.dll", ExactSpelling = true)]
    private static extern uint MsiViewFetch(uint view, out uint record);
    [DllImport("msi.dll", ExactSpelling = true)]
    private static extern uint MsiRecordDataSize(uint record, uint field);
    [DllImport("msi.dll", ExactSpelling = true)]
    private static extern uint MsiRecordReadStream(uint record, uint field, [Out] byte[] buffer, ref uint size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetModuleHandleExW(uint flags, string moduleName, out nint module);
}
