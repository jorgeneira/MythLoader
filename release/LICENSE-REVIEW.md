# Local preview licensing inventory

This file records the build inputs and outstanding publication decisions. It grants no license to MythLoader or to any game content.

## Application

The repository has no project license chosen by its owner. Keep this candidate private. Before public distribution, the owner should select terms for the application, review naming and branding, and check the redistribution and end-user terms for the bundled Windows components. No external publication or code signing is part of this build.

## Runtime components

The Windows x64 publish resolves the two .NET runtime packs below at 10.0.16. Their NuGet metadata identifies the same source revision, [70751fcf](https://github.com/dotnet/dotnet/tree/70751fcf866e05a69b085a8d9e233b5da81aef80). The package contains the corresponding runtime license files and notices. Recheck the inventory when changing runtime versions.

- Microsoft.NETCore.App.Runtime.win-x64. See notices/Runtime-MIT.txt and notices/Runtime-THIRD-PARTY-NOTICES.txt.
- Microsoft.WindowsDesktop.App.Runtime.win-x64. See notices/Desktop-MIT.txt and the [WPF](https://github.com/dotnet/dotnet/blob/70751fcf866e05a69b085a8d9e233b5da81aef80/src/wpf/THIRD-PARTY-NOTICES.TXT) and [Windows Forms](https://github.com/dotnet/dotnet/blob/70751fcf866e05a69b085a8d9e233b5da81aef80/src/winforms/THIRD-PARTY-NOTICES.TXT) notices in the same folder.

[Microsoft's Windows license inventory](https://github.com/dotnet/core/blob/main/license-information-windows.md) identifies exceptions to the MIT metadata. The single-file Windows runtime and WPF native components including PresentationNative_cor3.dll, vcruntime140_cor3.dll and wpfgfx_cor3.dll are covered by the .NET Library License. See notices/DotNet-Library-License.txt. For D3DCompiler_47_cor3.dll consult the [Windows SDK terms](https://learn.microsoft.com/en-us/legal/windows-sdk/license). Review these terms for the intended distribution channel before publishing.

## Outside the package

The test runner, xUnit, development SDK binaries, toolkit, player settings, raw logs and all game and mod assets are excluded. Windows Shell and Xbox PC activation use services already present on the player's machine. This is an independent utility. The included JSON uses invented folder identifiers.
