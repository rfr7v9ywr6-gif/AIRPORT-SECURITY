# AIRPORT SECURITY — 追加グラフィック素材のライセンス記録

導入日：2026-12-06　入手元：Fab（https://www.fab.com/）。無料素材のみで、購入・契約はしていない。
ライセンスと作者は、Fab の各素材ページ（公開情報）で確認した。

- **CC-BY**（クリエイティブ・コモンズ 表示 4.0）：商用利用可。**ゲーム内のクレジットに作者名と素材名の記載が必要**。
- **Fab Standard License**（表示は Personal / Professional）：商用利用可。素材ファイルそのものの再配布は不可。クレジット表記は不要。

| 素材（Fab の名前） | 作者 | ライセンス | Fab のページ | 置き場所 |
|---|---|---|---|---|
| Waiting Chair | creativeBeast | Fab Standard | https://www.fab.com/listings/680eb843-562f-46fb-b06a-ca5bbaab96a6 | Furniture/WaitingChair |
| Office Chair | crow | CC-BY | https://www.fab.com/listings/1945016c-8094-46d1-9e8f-5d10bbd0c2f1 | Furniture/OfficeChair |
| Executive Office Chair | Hane Studios | Fab Standard | https://www.fab.com/listings/fcafeeb0-ab58-44b8-91fd-4d24662823ea | Furniture/ExecutiveChair |
| Modern Office Table | Ekene | CC-BY | https://www.fab.com/listings/c2a3f1b8-ba63-43d3-a89f-7c5999f01dbf | Furniture/OfficeTable |
| （机の木目テクスチャ Wood023） | ambientCG | CC0 | https://ambientcg.com/view?id=Wood023 | Furniture/OfficeTable/Textures |
| High Definition Television/Computer Monitor | Glowbox3D | CC-BY | https://www.fab.com/listings/3d1e4027-56ad-4be4-af7e-85e0535ee097 | Props/Monitor |
| Mechanical Keyboard ※ | KAHYIO | Fab Standard | https://www.fab.com/listings/c1ffa2bd-d064-4675-ac58-996267f920bd | Props/Keyboard |
| Low poly suitcase prop pack (5 variants) | Lizard3D | CC-BY | https://www.fab.com/listings/1b967312-b5f3-4b6b-8a5f-5bcd12f5f89d | Props/SuitcasePack |
| Office Suitcase - 3D Model | Weighted Normal | CC-BY | https://www.fab.com/listings/8f6097e2-aeb7-4820-846c-862e55f8cc3a | Props/OfficeSuitcase |
| Steamer Suitcase | Krag Studio | CC-BY | https://www.fab.com/listings/55c943e6-a53c-4bdd-a848-4a4107ceab6b | Props/SteamerSuitcase |
| [FREE] Pothos Potted Plant - Money Plant | AllQuad | CC-BY | https://www.fab.com/listings/e4628735-9b65-48de-8fec-751e2257aa69 | Props/PothosPlant |
| Optimized Potted Plants | Nicholas 3D | CC-BY | https://www.fab.com/listings/f37cf699-c332-49a3-ba04-d45575936802 | Props/PottedPlants |
| Trash Can（Quixel Megascans, ID uhrgdbffa） | Quixel | Fab Standard | Fab の Megascans「Trash Can」 | Props/TrashCan |
| American Style Outdoor Metal Trash Can | AJ STUDIO | CC-BY | https://www.fab.com/listings/5239f1c4-9169-4800-ade6-0bb2ee8a5432 | Props/SteelTrashCan |
| Lighting Fixture - 3D Recessed Light | marc sawyer | CC-BY | https://www.fab.com/listings/faf3886f-003d-4ce1-b141-fd9e4bb3e314 | Environment/RecessedLight |

※ キーボードは、ダウンロードしたファイル名（prokeyboardrgb.fbx）が素材名と違う。ファイルの大きさ（約 1MB）が一致する Fab の無料素材「Mechanical Keyboard」と判断した。Fab のライブラリで要確認。
Fab の無料素材は CC-BY か Fab Standard のどちらかなので、どちらであっても商用利用はできる。

## 導入しなかった素材
| 素材 | 作者 | 理由 |
|---|---|---|
| Trash bin metal waste garbage can | matousekfoto（CC-BY） | 写真スキャンそのままで 44 万三角形と重すぎる（M3・8GB の方針に合わない）。軽くすれば使える |

## ゲームのクレジット
シーンに置いた素材の作者名は、エンディングのクレジット（Scripts/UI/EndingUI.cs の「3D MODELS」）に記載済み。

## クレジットの文（参考）
```
3D models (CC BY 4.0, via Fab):
"Office Chair" by crow / "Modern Office Table" by Ekene /
"High Definition Television/Computer Monitor" by Glowbox3D /
"Low poly suitcase prop pack" by Lizard3D / "Office Suitcase" by Weighted Normal /
"Steamer Suitcase" by Krag Studio / "Pothos Potted Plant" by AllQuad /
"Optimized Potted Plants" by Nicholas 3D / "Lighting Fixture - 3D Recessed Light" by marc sawyer
Textures: ambientCG (CC0)
```
シーンに置いた素材だけがゲームのビルドに含まれる（置いた場所：SCENE_PLAN.md）。

## 元のファイルからの変更
- 2048px を超えるテクスチャは 2048px に縮小した（元のファイルは ~/Downloads に残っている）。
- Steamer Suitcase：FBX に埋め込まれていたテクスチャを PNG に取り出し、埋め込みなしの FBX に書き出した（150MB → 0.7MB）。
- Recessed Light：Blender 形式（.blend）を FBX に変換した（Unity が Blender に頼らずに読み込めるように）。
- URP 用のマスク画像（メタリック＋なめらかさ）と、葉の切り抜き用の画像を `Textures/Generated` に作った。
- 形やポリゴン数は変えていない。プレハブは実寸に合わせて拡大縮小している（Editor/GraphicsAssetSetup.cs）。
