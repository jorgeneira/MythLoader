# MythLoader licensing and distribution inventory

Copyright (c) 2026 Jorge Neira. The MIT license in LICENSE covers the original MythLoader code, documentation and artwork. Third-party software retains its own terms. No game content is licensed or distributed here.

## Application

MythLoader uses an original M and star icon. Game and platform names identify compatibility only. This independent utility is not endorsed by Microsoft or the game developers. The preview is unsigned.

## Lightweight package

The -lite ZIP relies on the separately installed Windows x64 .NET 10 Desktop Runtime. It includes the .NET app host, its MIT license and third-party notices. It omits the shared runtime, WPF native libraries and Windows SDK compiler. The remaining runtime inventory below applies to the self-contained ZIP only.

## Self-contained package

The Windows x64 publish resolves the two .NET runtime packs below at 10.0.16. Their NuGet metadata identifies the same source revision, [70751fcf](https://github.com/dotnet/dotnet/tree/70751fcf866e05a69b085a8d9e233b5da81aef80). The package contains the corresponding runtime license files and notices. Recheck the inventory when changing runtime versions.

- Microsoft.NETCore.App.Runtime.win-x64. See notices/Runtime-MIT.txt and notices/Runtime-THIRD-PARTY-NOTICES.txt.
- Microsoft.WindowsDesktop.App.Runtime.win-x64. See notices/Desktop-MIT.txt and the [WPF](https://github.com/dotnet/dotnet/blob/70751fcf866e05a69b085a8d9e233b5da81aef80/src/wpf/THIRD-PARTY-NOTICES.TXT) and [Windows Forms](https://github.com/dotnet/dotnet/blob/70751fcf866e05a69b085a8d9e233b5da81aef80/src/winforms/THIRD-PARTY-NOTICES.TXT) notices in the same folder.

[Microsoft's Windows license inventory](https://github.com/dotnet/core/blob/main/license-information-windows.md) identifies exceptions to the MIT metadata. The single-file Windows runtime and WPF native components including PresentationNative_cor3.dll, vcruntime140_cor3.dll and wpfgfx_cor3.dll are covered by the .NET Library License. See notices/DotNet-Library-License.txt. For D3DCompiler_47_cor3.dll consult the [Windows SDK terms](https://learn.microsoft.com/en-us/legal/windows-sdk/license). See also the [.NET Library terms](https://dotnet.microsoft.com/en-us/dotnet_library_license.htm).

Before distributing the self-contained ZIP, review the applicable Microsoft terms for the intended channel, including end-user and distributor agreement, indemnity, notices and restrictions on branding. The ZIP includes notices and the program carries copyright metadata. This build has no mechanism to collect agreement. Keep it private pending confirmation of how the channel meets those terms. The project's MIT license does not replace them.

## Outside the package

The test runner, xUnit, development SDK binaries, toolkit, player settings, raw logs and all game and mod assets are excluded. Windows Shell and Xbox PC activation use services already present on the player's machine. The Steam option asks Windows to open a fixed Steam URL through the installed client. No Steam software is bundled. This is an independent utility. The included JSON uses invented folder identifiers.
