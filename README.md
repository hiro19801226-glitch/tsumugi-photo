# つむぎ撮影（Tsumugi Photo）

改変した姿、Unityの中で綺麗に撮る。

アバターの写真を、Unity の中だけで撮るための Editor 拡張です。Unity 2022.3.22f1 用で、VRChat SDK には依存しません。

![撮影スタジオの画面](docs/images/window.png)

- 使い方・動作環境・確かめた範囲・更新のしかた・利用規約：[README_ja.md](Assets/TsumugiPhoto/README_ja.md)
- English: [README_en.md](Assets/TsumugiPhoto/README_en.md)

## 開発者向け

### 自動テスト
このリポジトリを Unity 2022.3.22f1 で開き、Window → General → Test Runner の EditMode タブで実行します。

### 配布用パッケージの作成
1. Unity 2022.3.22f1 の新しいプロジェクトの `Assets` に、`Assets/TsumugiPhoto` と `Assets/TsumugiPhoto.meta` をコピーする（`.meta` も必ず一緒に）
2. Project ウィンドウで `Assets/TsumugiPhoto` を右クリックし、Export Package... を選ぶ
3. Include dependencies のチェックを外し、一覧が `Assets/TsumugiPhoto` の中だけになっていることを確かめて書き出す

## ショップ
tsumugi-tool: https://tsumugi-tool.booth.pm/
