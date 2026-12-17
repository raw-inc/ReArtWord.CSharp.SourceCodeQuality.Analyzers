# Third-party notices

本リポジトリのビルド・解析・コード修正・テストで使用する依存ライブラリとデータの一覧です。
各ライブラリには、本体とは別にそれぞれのライセンス条件と著作権表示が適用されます。
アナライザーの配布パッケージには、自身のDLLとライセンス関連ファイルを格納し、Roslynやテスト用ライブラリのDLLは同梱しません。

本体の適用条件は [NOTICE](NOTICE) を参照してください。
以下は、解決されたNuGetパッケージのメタデータと、パッケージ内のLICENSE・NOTICEに基づく表記です。

## ビルドと解析

### Microsoft.CodeAnalysis.Analyzers 3.11.0

- 用途：アナライザー実装の検査（直接参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.CodeAnalysis.Analyzers](https://github.com/dotnet/roslyn-analyzers)
- パッケージ内の関連ファイル：`ThirdPartyNotices.txt`

### Microsoft.CodeAnalysis.CSharp 4.13.0

- 用途：C#の構文・意味解析（直接参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.CodeAnalysis.CSharp](https://github.com/dotnet/roslyn)
- パッケージ内の関連ファイル：`ThirdPartyNotices.rtf`

### Microsoft.CodeAnalysis.Common 4.13.0

- 用途：Roslynの解析基盤（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.CodeAnalysis.Common](https://github.com/dotnet/roslyn)
- パッケージ内の関連ファイル：`ThirdPartyNotices.rtf`

### Microsoft.CodeAnalysis.NetAnalyzers 10.0.100

- 用途：.NETの静的解析（直接参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.CodeAnalysis.NetAnalyzers](https://github.com/dotnet/dotnet)
- パッケージ内の関連ファイル：`ThirdPartyNotices.txt`

### NETStandard.Library 2.0.3

- 用途：netstandard2.0の参照アセンブリ（SDKによる参照）
- 著作者：Microsoft
- 著作権表記：.NET Foundation and Contributors
- ライセンス：[MIT](https://github.com/dotnet/standard/blob/master/LICENSE.TXT)
- 配布元：[NETStandard.Library](https://dot.net/)
- パッケージ内の関連ファイル：`LICENSE.TXT` / `THIRD-PARTY-NOTICES.TXT`

### Microsoft.NETCore.Platforms 1.1.0

- 用途：NETStandard.Libraryが参照するプラットフォーム情報（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[Microsoft .NET Library License](http://go.microsoft.com/fwlink/?LinkId=329770)
- 配布元：[Microsoft.NETCore.Platforms](https://dot.net/)
- パッケージ内の関連ファイル：`dotnet_library_license.txt` / `ThirdPartyNotices.txt`

### System.Buffers 4.5.1

- 用途：Roslynが使用する.NETの基本機能（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://github.com/dotnet/corefx/blob/master/LICENSE.TXT)
- 配布元：[System.Buffers](https://dot.net/)
- パッケージ内の関連ファイル：`LICENSE.TXT` / `THIRD-PARTY-NOTICES.TXT`

### System.Collections.Immutable 8.0.0

- 用途：Roslynの解析基盤（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Collections.Immutable](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT` / `THIRD-PARTY-NOTICES.TXT`

### System.Memory 4.5.5

- 用途：Roslynが使用する.NETの基本機能（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://github.com/dotnet/corefx/blob/master/LICENSE.TXT)
- 配布元：[System.Memory](https://dot.net/)
- パッケージ内の関連ファイル：`LICENSE.TXT` / `THIRD-PARTY-NOTICES.TXT`

### System.Numerics.Vectors 4.5.0

- 用途：Roslynが使用する.NETの基本機能（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://github.com/dotnet/corefx/blob/master/LICENSE.TXT)
- 配布元：[System.Numerics.Vectors](https://dot.net/)
- パッケージ内の関連ファイル：`LICENSE.TXT` / `THIRD-PARTY-NOTICES.TXT`

### System.Reflection.Metadata 8.0.0

- 用途：Roslynの解析基盤（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Reflection.Metadata](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT` / `THIRD-PARTY-NOTICES.TXT`

### System.Runtime.CompilerServices.Unsafe 6.0.0

- 用途：Roslynが使用する.NETの基本機能（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Runtime.CompilerServices.Unsafe](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT` / `THIRD-PARTY-NOTICES.TXT`

### System.Text.Encoding.CodePages 7.0.0

- 用途：Roslynの解析基盤（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Text.Encoding.CodePages](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT` / `THIRD-PARTY-NOTICES.TXT`

### System.Threading.Tasks.Extensions 4.5.4

- 用途：Roslynが使用する.NETの基本機能（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://github.com/dotnet/corefx/blob/master/LICENSE.TXT)
- 配布元：[System.Threading.Tasks.Extensions](https://dot.net/)
- パッケージ内の関連ファイル：`LICENSE.TXT` / `THIRD-PARTY-NOTICES.TXT`

## コード修正

### Microsoft.CodeAnalysis.CSharp.Workspaces 4.13.0

- 用途：C#のコード修正（直接参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.CodeAnalysis.CSharp.Workspaces](https://github.com/dotnet/roslyn)
- パッケージ内の関連ファイル：`ThirdPartyNotices.rtf`

### Microsoft.CodeAnalysis.Workspaces.Common 4.13.0

- 用途：文書の編集と修正操作（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.CodeAnalysis.Workspaces.Common](https://github.com/dotnet/roslyn)
- パッケージ内の関連ファイル：`ThirdPartyNotices.rtf`

### Humanizer.Core 2.14.1

- 用途：Workspacesでの文字列処理（依存パッケージを通じた参照）
- 著作者：Mehdi Khalili, Claire Novotny
- 著作権表記：Copyright (c) .NET Foundation and Contributors
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Humanizer.Core](https://github.com/Humanizr/Humanizer)
- パッケージ内の関連ファイル：なし

### Microsoft.Bcl.AsyncInterfaces 8.0.0

- 用途：非同期インターフェイス（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.Bcl.AsyncInterfaces](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT`、`THIRD-PARTY-NOTICES.TXT`

### System.Composition 8.0.0

- 用途：修正プロバイダーの構成（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Composition](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT`、`THIRD-PARTY-NOTICES.TXT`

### System.Composition.AttributedModel 8.0.0

- 用途：エクスポート属性（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Composition.AttributedModel](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT`、`THIRD-PARTY-NOTICES.TXT`

### System.Composition.Convention 8.0.0

- 用途：構成規約（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Composition.Convention](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT`、`THIRD-PARTY-NOTICES.TXT`

### System.Composition.Hosting 8.0.0

- 用途：コンポーネントの読み込み（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Composition.Hosting](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT`、`THIRD-PARTY-NOTICES.TXT`

### System.Composition.Runtime 8.0.0

- 用途：コンポーネントの解決（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Composition.Runtime](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT`、`THIRD-PARTY-NOTICES.TXT`

### System.Composition.TypedParts 8.0.0

- 用途：型に基づく構成（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Composition.TypedParts](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT`、`THIRD-PARTY-NOTICES.TXT`

### System.IO.Pipelines 8.0.0

- 用途：入出力のバッファー管理（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.IO.Pipelines](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT`、`THIRD-PARTY-NOTICES.TXT`

### System.Threading.Channels 7.0.0

- 用途：非同期処理間のデータ受け渡し（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[System.Threading.Channels](https://github.com/dotnet/runtime)
- パッケージ内の関連ファイル：`LICENSE.TXT`、`THIRD-PARTY-NOTICES.TXT`

## テストとカバレッジ

### CommunityToolkit.Mvvm 8.4.2

- 用途：MVVMの属性とコード修正の検証（テストのみで直接参照）
- 著作者：Microsoft
- 著作権表記：(c) .NET Foundation and Contributors. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet)
- パッケージ内の関連ファイル：`License.md`、`ThirdPartyNotices.txt`

### Microsoft.NET.Test.Sdk 17.14.1

- 用途：テストプロジェクト（直接参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.NET.Test.Sdk](https://github.com/microsoft/vstest)
- パッケージ内の関連ファイル：なし

### Microsoft.CodeCoverage 17.14.1

- 用途：テストとカバレッジの計測（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.CodeCoverage](https://github.com/microsoft/vstest)
- パッケージ内の関連ファイル：`ThirdPartyNotices.txt` / `build/netstandard2.0/ThirdPartyNotices.txt`

### Microsoft.TestPlatform.ObjectModel 17.14.1

- 用途：テスト基盤（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.TestPlatform.ObjectModel](https://github.com/microsoft/vstest)
- パッケージ内の関連ファイル：なし

### Microsoft.TestPlatform.TestHost 17.14.1

- 用途：テスト基盤（依存パッケージを通じた参照）
- 著作者：Microsoft
- 著作権表記：© Microsoft Corporation. All rights reserved.
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Microsoft.TestPlatform.TestHost](https://github.com/microsoft/vstest)
- パッケージ内の関連ファイル：`ThirdPartyNotices.txt`

### coverlet.collector 6.0.4

- 用途：テストプロジェクト（直接参照）
- 著作者：tonerdo
- 著作権表記：パッケージに記載なし
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[coverlet.collector](https://github.com/coverlet-coverage/coverlet)
- パッケージ内の関連ファイル：なし

### Newtonsoft.Json 13.0.3

- 用途：テスト基盤（依存パッケージを通じた参照）
- 著作者：James Newton-King
- 著作権表記：Copyright © James Newton-King 2008
- ライセンス：[MIT](https://licenses.nuget.org/MIT)
- 配布元：[Newtonsoft.Json](https://github.com/JamesNK/Newtonsoft.Json)
- パッケージ内の関連ファイル：`LICENSE.md`

### xunit 2.9.3

- 用途：テストプロジェクト（直接参照）
- 著作者：jnewkirk, bradwilson
- 著作権表記：Copyright (C) .NET Foundation
- ライセンス：[Apache-2.0](https://licenses.nuget.org/Apache-2.0)
- 配布元：[xunit](https://github.com/xunit/xunit)
- パッケージ内の関連ファイル：なし

### xunit.runner.visualstudio 3.1.4

- 用途：テストランナー（直接参照）
- 著作者：jnewkirk, bradwilson
- 著作権表記：Copyright (C) .NET Foundation
- ライセンス：[Apache-2.0](https://licenses.nuget.org/Apache-2.0)
- 配布元：[xunit.runner.visualstudio](https://github.com/xunit/visualstudio.xunit)
- パッケージ内の関連ファイル：なし

### xunit.abstractions 2.0.3

- 用途：xUnitの実行基盤（依存パッケージを通じた参照）
- 著作者：James Newkirk, Brad Wilson
- 著作権表記：パッケージに記載なし
- ライセンス：[パッケージが示すライセンスURL](https://raw.githubusercontent.com/xunit/xunit/master/license.txt)
- 配布元：[xunit.abstractions](https://github.com/xunit/xunit)
- パッケージ内の関連ファイル：なし

### xunit.analyzers 1.18.0

- 用途：xUnitテストの静的解析（依存パッケージを通じた参照）
- 著作者：jnewkirk, bradwilson, marcind
- 著作権表記：Copyright (C) .NET Foundation
- ライセンス：[Apache-2.0](https://licenses.nuget.org/Apache-2.0)
- 配布元：[xunit.analyzers](https://github.com/xunit/xunit.analyzers)
- パッケージ内の関連ファイル：なし

### xunit.assert 2.9.3

- 用途：xUnitの実行基盤（依存パッケージを通じた参照）
- 著作者：jnewkirk, bradwilson
- 著作権表記：Copyright (C) .NET Foundation
- ライセンス：[Apache-2.0](https://licenses.nuget.org/Apache-2.0)
- 配布元：[xunit.assert](https://github.com/xunit/xunit)
- パッケージ内の関連ファイル：なし

### xunit.core 2.9.3

- 用途：xUnitの実行基盤（依存パッケージを通じた参照）
- 著作者：jnewkirk, bradwilson
- 著作権表記：Copyright (C) .NET Foundation
- ライセンス：[Apache-2.0](https://licenses.nuget.org/Apache-2.0)
- 配布元：[xunit.core](https://github.com/xunit/xunit)
- パッケージ内の関連ファイル：なし

### xunit.extensibility.core 2.9.3

- 用途：xUnitの実行基盤（依存パッケージを通じた参照）
- 著作者：jnewkirk, bradwilson
- 著作権表記：Copyright (C) .NET Foundation
- ライセンス：[Apache-2.0](https://licenses.nuget.org/Apache-2.0)
- 配布元：[xunit.extensibility.core](https://github.com/xunit/xunit)
- パッケージ内の関連ファイル：なし

### xunit.extensibility.execution 2.9.3

- 用途：xUnitの実行基盤（依存パッケージを通じた参照）
- 著作者：jnewkirk, bradwilson
- 著作権表記：Copyright (C) .NET Foundation
- ライセンス：[Apache-2.0](https://licenses.nuget.org/Apache-2.0)
- 配布元：[xunit.extensibility.execution](https://github.com/xunit/xunit)
- パッケージ内の関連ファイル：なし

## 文字幅の判定に使うデータ

CoreのRAW456・RAW468・RAW469では、[Unicode Character Database 17.0.0 の EastAsianWidth.txt](https://www.unicode.org/Public/17.0.0/ucd/EastAsianWidth.txt) から
WideとFullwidthの範囲を抽出し、隣接する区間をまとめて使用しています。

```text
UNICODE LICENSE V3

COPYRIGHT AND PERMISSION NOTICE

Copyright © 1991-2026 Unicode, Inc.

NOTICE TO USER: Carefully read the following legal agreement. BY
DOWNLOADING, INSTALLING, COPYING OR OTHERWISE USING DATA FILES, AND/OR
SOFTWARE, YOU UNEQUIVOCALLY ACCEPT, AND AGREE TO BE BOUND BY, ALL OF THE
TERMS AND CONDITIONS OF THIS AGREEMENT. IF YOU DO NOT AGREE, DO NOT
DOWNLOAD, INSTALL, COPY, DISTRIBUTE OR USE THE DATA FILES OR SOFTWARE.

Permission is hereby granted, free of charge, to any person obtaining a
copy of data files and any associated documentation (the "Data Files") or
software and any associated documentation (the "Software") to deal in the
Data Files or Software without restriction, including without limitation
the rights to use, copy, modify, merge, publish, distribute, and/or sell
copies of the Data Files or Software, and to permit persons to whom the
Data Files or Software are furnished to do so, provided that either (a)
this copyright and permission notice appear with all copies of the Data
Files or Software, or (b) this copyright and permission notice appear in
associated Documentation.

THE DATA FILES AND SOFTWARE ARE PROVIDED "AS IS", WITHOUT WARRANTY OF ANY
KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT OF
THIRD PARTY RIGHTS.

IN NO EVENT SHALL THE COPYRIGHT HOLDER OR HOLDERS INCLUDED IN THIS NOTICE
BE LIABLE FOR ANY CLAIM, OR ANY SPECIAL INDIRECT OR CONSEQUENTIAL DAMAGES,
OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS,
WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION,
ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THE DATA
FILES OR SOFTWARE.

Except as contained in this notice, the name of a copyright holder shall
not be used in advertising or otherwise to promote the sale, use or other
dealings in these Data Files or Software without prior written
authorization of the copyright holder.
```

## 依存関係を更新するとき

リポジトリのルートで解決結果を確認し、変更したパッケージのメタデータと同梱表記を見直してください。

```powershell
dotnet list ReArtWord.CSharp.SourceCodeQuality.Analyzers.slnx package --include-transitive
```

配布物の内容と利用先での確認手順は、[リリースする](docs/development/releases.md)にまとめています。
