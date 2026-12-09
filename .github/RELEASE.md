# リリース手順（開発メモ）

更新のお知らせは VPM リスティング（`unimuse-vpm-repos/BManager/index.json`）を見て出る。
**リスティングを更新した瞬間に unitypackage 版のユーザーにも「BOOTH で公開されています」と表示される**ため、
BOOTH への掲載を先に済ませ、リスティングの更新を最後にする。

1. バージョンを上げる（2か所を同じ値に）
   - `package.json` の `version`
   - `Editor/BManagerVersion.cs` の `Current`
2. 新しく追加したファイルがあれば、Unity で生成された `.meta` も一緒にコミットする
   （`.meta` が無いと unitypackage の作成が止まる。GUID を両形態で揃えるため必須）
3. ローカルで unitypackage を作る（リポジトリ直下で実行）

   ```powershell
   python "Tools~/build_release.py"
   ```

   - `_配布物/リリース/vX.Y.Z/` に BOOTH 用の `BManager_vX.Y.Z.zip` と、確認用の unitypackage ができる
   - package.json と BManagerVersion.Current の版がずれている場合や、`.meta` が無いファイルがある場合は作られない
4. `BManager_vX.Y.Z.unitypackage` を新しい Unity プロジェクトにインポートし、コンパイルエラーが無いことを確認する
5. `vX.Y.Z` タグを push する
   - CI が版の一致（タグ・package.json・BManagerVersion）を確認し、GitHub Release に VCC 用の zip を添付する
6. BOOTH に `BManager_vX.Y.Z.zip` をアップロードし、商品ページを更新する
7. **最後に** `unimuse-vpm-repos/BManager/index.json` に新バージョンを追加して公開する
8. 動作確認
   - VCC 版・unitypackage 版それぞれで、旧版の環境に更新のお知らせが出ること
   - unitypackage 版を旧版の上に上書きインポートして正常に動くこと

## BOOTH 説明文に入れる注意書き（案）

> ■ 導入について
> B-Manager は VCC 版と unitypackage 版（このページ）があります。機能は同じです。
> **どちらか一方だけを導入してください。** 両方入れるとエラーになります。
> VCC 版から切り替える場合は、先に VCC で B-Manager を削除してからインポートしてください。
> 登録データはそのまま引き継がれます。
>
> ■ 更新について
> 新しいバージョンが公開されると、Unity 上でお知らせが表示されます。
> ダウンロードした新しい unitypackage を、今の B-Manager の上にそのままインポートすれば更新できます。
