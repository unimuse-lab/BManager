/// <summary>
/// バージョンと配布先 URL の定数。URL を変えるときはここだけを直す。
/// </summary>
public static class BManagerVersion
{
    /// <summary>
    /// unitypackage 版の現在版（package.json が無いため）。
    /// リリース時は package.json の version と必ず同じ値にする（タグ公開時に CI が一致を検査する）。
    /// </summary>
    public const string Current = "1.5.0";

    /// <summary>最新版の取得元。VCC 用の VPM リスティングを両形態で共用する。</summary>
    public const string ListingUrl = "https://unimuse-lab.github.io/unimuse-vpm-repos/BManager/index.json";

    /// <summary>BOOTH の B-Manager 商品ページ。</summary>
    public const string BoothUrl = "https://unimuselab.booth.pm/items/7926537";
}
