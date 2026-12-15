# ReArtWord.CSharp.SourceCodeQuality.MVVM.Analyzers

CommunityToolkit.Mvvmを使うViewModelの変更通知、コマンド、画面との依存関係を検査します。
Coreと併用し、MVVMを実装するプロジェクトへ追加してください。CommunityToolkit.Mvvmは、利用先プロジェクトで別途参照します。

対応するIDEでは、`RelayCommand` と `NotifyPropertyChangedFor` の属性引数を、参照先が確定できる場合に `nameof` へ変更できます。

## 導入する

利用先の `.csproj` の `ItemGroup` に追加してください。
中央パッケージ管理を使う場合は、バージョンを `Directory.Packages.props` に記述します。

```xml
<PackageReference Include="ReArtWord.CSharp.SourceCodeQuality.MVVM.Analyzers"
                  Version="1.3.1"
                  PrivateAssets="all"
                  IncludeAssets="runtime; build; native; contentfiles; analyzers; buildtransitive" />
```

ソース参照・DLL参照を含む手順は[導入する](https://github.com/raw-inc/ReArtWord.CSharp.SourceCodeQuality.Analyzers/blob/main/docs/guides/installation.md)を参照してください。
v1.3.1は.NET SDK 10.0.400で検証しています。

## ルールと設定

- [MVVMのルール一覧](https://github.com/raw-inc/ReArtWord.CSharp.SourceCodeQuality.Analyzers/blob/main/docs/rules/mvvm.md)
- [検査を設定する](https://github.com/raw-inc/ReArtWord.CSharp.SourceCodeQuality.Analyzers/blob/main/docs/guides/configuration.md)
- [困ったとき](https://github.com/raw-inc/ReArtWord.CSharp.SourceCodeQuality.Analyzers/blob/main/docs/guides/troubleshooting.md)

## ライセンス

本パッケージは **LGPL-3.0-or-later** で提供します。

Copyright (C) 2026 raw inc. and Tomonari Hayashi

`LICENSE`、`licenses/GPL-3.0.txt`、`NOTICE`、`THIRD_PARTY_NOTICES.md` を同梱しています。
