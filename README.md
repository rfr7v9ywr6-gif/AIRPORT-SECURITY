# AIRPORT SECURITY

空港の保安検査・税関検査シミュレーションゲーム（Unity 6 / URP）。

- Unity：6000.6.11f1
- 起動シーン：`Assets/_Project/Scenes/Checkpoint.unity`
  - このシーンはコードで作っている：メニューの `CheckpointBuilder`、または `-executeMethod AirportSecurity.EditorTools.CheckpointBuilder.BuildFromCommandLine`
- 自動テスト：PlayMode テスト（`Assets/_Project/Tests/PlayMode`）

## 3D 素材について
追加の 3D 素材は Fab の無料素材を使っています。作者とライセンスは `Assets/Graphics/Documentation/LICENSES.md` にあります。

- **CC-BY / CC0 の素材**：このリポジトリに含めています。作者名はゲーム内のクレジットにも表示しています。
- **Fab Standard License の素材**：素材ファイルの再配布が禁止されているため、含めていません（`.gitignore` で除外）。
  - 対象：Waiting Chair、Executive Office Chair、Mechanical Keyboard、Megascans Trash Can
  - 素材が無くても、ゲームは動きます。その場所は元の箱形の家具の見た目になります。
  - 使う場合は、Fab から各自ダウンロードして `LICENSES.md` の場所に置いてください。そのあと `GraphicsAssetSetup` を実行し、シーンを作り直します。

## 注意
ゲーム内の規則・手続きは、ゲーム用に大幅に簡略化したものです。登場する人物・団体・便名は架空のものです。
