# SqlStudio MSI (WiX 7)

The installer uses **WiX Toolset 7.0.0**, pinned in `SqlStudio.wixproj`.
NuGet restores the SDK and extensions; a global WiX installation and WiX 3
targets are not needed. `MySQLCA/MySQLCA.csproj` targets .NET 10 and is published
as a native DLL with NativeAOT, without DTF or a .NET Framework dependency.
The `http://wixtoolset.org/schemas/v4/wxs` namespace is also used by WiX 7.

## Prerequisites

- Windows x64 with Visual Studio 2026 and the .NET 10 SDK (a newer SDK that
  supports targeting .NET 10 also works).
- The v145 C++ toolset with MSVC 14.52 or newer, including its matching x64 ATL
  component. The Windows C++ project files, build script and CI use v145,
  including when the solution is built directly in Visual Studio.
- The x64 .NET Desktop Runtime 10 on target machines. The application uses a
  framework-dependent folder deployment; a plain .NET runtime is insufficient
  for its Windows Forms UI. The MSI checks for a compatible 10.0 patch version.
- Visual C++ build tools and a Windows SDK for publishing the NativeAOT custom
  actions. Their native DLL contains its own runtime; it does not require an
  installed .NET runtime. The application still requires Desktop Runtime 10.
- A complete staged application distribution, such as the unpacked portable
  .zip from `build/zip/make_zip.ps1` (it includes the Visual C++ runtime).
  Build the application with `build/windows/compile.ps1` first: it restores the
  mixed solution with Visual Studio MSBuild and publishes the managed app into
  the shared output folder. The payload must contain `SqlStudio.exe`,
  `SqlStudio.dll`, `SqlStudio.runtimeconfig.json` and `SqlStudio.deps.json`, plus
  the native modules, Python runtime and data files staged alongside them.
  Packaging does not build SqlStudio. Every file in the distribution is
  installed: `source/sql_studio_fragment.xml` lists only the files that need
  hand-authored entries (SqlStudio.exe with its file associations, the README
  and license) and harvests the rest at build time with a `Files` element.
- WiX 7 EULA acceptance. Review the
  [WiX OSMF terms and acceptance instructions](https://docs.firegiant.com/wix/osmf/).
  The CI workflow accepts them with `-p:AcceptEula=wix7`; the checked-in
  projects do not, so a local build needs the same property.

## Build with the SDK

From the repository root, for example:

```powershell
dotnet build build/msi/SqlStudio.wixproj -c Release `
  -p:Edition=debug -p:ProductVersion=1.0.0 `
  -p:InstallerPlatform=x64 -p:Platform=x64 `
  "-p:PayloadDirectory=D:\path\to\staged\distribution"
```

If you have reviewed and accepted the WiX terms, add `-p:AcceptEula=wix7` to the
command (including in CI), or use WiX's documented per-user acceptance mechanism.
Without acceptance, WiX reports `WIX7015`.

Supported editions are `community`, `commercial`, and `debug`; architectures are
`x86` and `x64`. Set both architecture properties to the same value so the MSI and
custom-action DLL use the same architecture. Versions use `major.minor.build`
within MSI limits (255.255.65535). The product display name retains major.minor.

The output is `build/msi/bin/<architecture>/<edition>/sql_studio.msi`. A direct
SDK build produces an unsigned MSI; the existing distribution/signing wrapper
remains available below. The build publishes `MySQLCA.dll` into
`obj/<architecture>/<edition>/<configuration>/MySQLCA-native/` before embedding
it in the MSI. The managed DLL produced by `dotnet build` alone is not embedded.
The four native exports retain the existing action names and MSI calling
convention. On their first invocation they pin their DLL until the host process
exits, because NativeAOT does not support unloading its runtime.

## Existing release wrapper

From a Visual Studio Developer Command Prompt in `build/msi`:

```bat
MakeSetup.bat community 1.0.0 win64
```

After reviewing and accepting the terms, `set WIX_ACCEPT_EULA=wix7` passes that
acceptance through NMake to the SDK build. The default payload directories remain
`bin/<architecture>/Release_OSS`, `Release`, and `Debug` for community, commercial,
and debug respectively.

The wrapper's existing optional `SIGN_USER SIGN_PASS` arguments, Oracle signing
client, distribution naming, and MD5 output are retained. They still require the
original release environment (`MSS_3DPARTY_PATH`, signing client, checksum tool,
and edition-specific license files). No signing service is invoked by an SDK build.

## Validation before release

From the repository root, build and publish the Windows application with:

```powershell
.\build\windows\compile.ps1 -Action build -Configuration Release -PlatformToolset v145
dotnet run --project testing/dotnet-runtime/RuntimeRegressionTests.csproj -c Release
dotnet run --project testing/dotnet-ui/UiCompatibilityTests.csproj -c Release
dotnet run --project testing/dotnet-ui/UiCompatibilityTests.csproj -c Release -- --interop-dir bin/x64/Release
```

The two package-free regression runners exercise single-instance IPC, managed
and COM drag data, image lifetime, visibility, and cancellation during tree model
replacement. They do not require a MySQL server. The third-party bundle must be
built with a toolset no newer than the application's linker; existing compatible
v143 or v145 native libraries can be reused with the v145 / MSVC 14.52+ linker.
Libraries compiled with `/GL` or `/LTCG` require the exact matching build tools.
The bundle must include the .NET 10 HTML Renderer from the current
`build_3rdparty.ps1` recipe. Ship a Visual C++ runtime at least as new as the
newest toolset used by an application component.
For an explicit older-toolset build, use a separate `-BundleDir` built with that
toolset. Reusing the same CMake cache or completion stamps across toolsets can
retain newer static libraries that an older linker cannot consume.
The UI runner's `--interop-dir` mode uses the built C++/CLI assembly: it JITs the
fill-layout methods and exercises hidden panel/group-box controls, including
the queued callback that applies child bounds. This catches invalid IL that
assembly loading and compilation alone do not detect.

After building the MSI, test the native custom-action exports without installing
the product (replace the distribution path with the staged directory):

```powershell
$nativeActions = (Resolve-Path build/msi/obj/x64/community/Release/MySQLCA-native/MySQLCA.dll).Path
dotnet build testing/dotnet-installer/NativeActionProbe.wixproj -c Release `
  "-p:NativeActionPath=$nativeActions" -p:InstallerPlatform=x64 -p:AcceptEula=wix7
dotnet run --project testing/dotnet-installer/InstallerCompatibilityTests.csproj -c Release -- `
  $nativeActions build/msi/bin/x64/community/sql_studio.msi D:\path\to\staged\distribution `
  artifacts/net10-installer-probe/x64/native-action-probe.msi
```

This opens an MSI session without executing its installation sequence and calls
the actual native exports against isolated fixtures under `artifacts`. It checks
the embedded DLL's SHA-256, MSI property access, return codes, Python compilation,
cleanup, Unicode and comma-containing paths, and module lifetime. The probe also
lets Windows Installer load and call all four immediate native actions; it never
runs INSTALL or registers a product. These checks do not replace an installation
test of deferred execution, elevation, rollback or upgrade behavior.

Build with a complete payload, inspect MSI validation output, then test fresh
install, repair, uninstall, and upgrade from an existing release in a disposable
Windows VM. Verify shortcuts and Python compilation/cleanup for each supported
architecture. Existing upgrade codes, component GUIDs, UI, and payload inventory
are retained. The optional `WB_UPGRADE_CA_PATH` upgrade DLL remains externally
supplied and must match the package architecture.
