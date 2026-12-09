using System;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 新しい版が公開されているかを確認し、導入形態に合わせて案内する。
/// ・VCC 版: VCC での更新を促す
/// ・unitypackage 版: BOOTH で公開されたことを知らせ、商品ページへ誘導する
/// 取得元は VPM リスティング。オフラインや取得失敗時は自動確認では何も表示しない。
/// </summary>
[InitializeOnLoad]
public static class BManagerUpdateChecker
{
    // 形態を切り替えても同じ記録を使うため、キーに形態を含めない
    private const string PREF_LAST_CHECK = "BManager_UpdateLastCheckTicks";
    private const string PREF_LATEST     = "BManager_UpdateLatestVersion";
    private const string PREF_SKIP       = "BManager_UpdateSkippedVersion";
    private static readonly TimeSpan INTERVAL = TimeSpan.FromHours(24);

    /// <summary>通知バーを「閉じる」で隠したか。エディタを再起動すると再表示する。</summary>
    private static bool _barDismissed;

    static BManagerUpdateChecker()
    {
        if (Application.isBatchMode) return;
        // スクリプト再コンパイルのたびに呼ばれるが、24時間の間隔制限で実際の通信は1日1回になる
        long last;
        long.TryParse(EditorPrefs.GetString(PREF_LAST_CHECK, "0"), out last);
        if (DateTime.UtcNow.Ticks - last < INTERVAL.Ticks) return;
        EditorApplication.delayCall += () => Check(false);
    }

    /// <summary>手動確認（ウィンドウの設定パネルのボタン）。24時間の間隔制限を無視して即確認する。</summary>
    public static void CheckNow() { Check(true); }

    private static async void Check(bool manual)
    {
        EditorPrefs.SetString(PREF_LAST_CHECK, DateTime.UtcNow.Ticks.ToString());

        string json = await BManagerBoothApi.DownloadText(BManagerVersion.ListingUrl, null);
        string latest = LatestFromListing(json);
        string current = BManagerDistribution.CurrentVersion;

        if (latest == null)
        {
            if (manual) Message(BManagerL10n.TrUpdate("update.failed"));
            return;
        }
        EditorPrefs.SetString(PREF_LATEST, latest);

        if (!IsNewer(latest, current))
        {
            if (manual) Message(BManagerL10n.TrUpdate("update.upToDate", current));
            return;
        }
        if (!manual && EditorPrefs.GetString(PREF_SKIP, "") == latest) return;

        ShowDialog(latest);
    }

    private static void ShowDialog(string latest)
    {
        bool vcc = BManagerDistribution.Type == BManagerDistribution.DistributionType.Vcc;
        // 戻り値: 0 = 左（ok）、1 = 「あとで」（× で閉じた場合もこれ）、2 = スキップ
        int r = EditorUtility.DisplayDialogComplex(
            BManagerL10n.TrUpdate("update.title"),
            NoticeText(latest),
            BManagerL10n.TrUpdate(vcc ? "update.ok" : "update.download"),
            BManagerL10n.TrUpdate("update.later"),
            BManagerL10n.TrUpdate("update.skip"));

        if (r == 0 && !vcc) Application.OpenURL(BManagerVersion.BoothUrl);
        if (r == 2) EditorPrefs.SetString(PREF_SKIP, latest);
    }

    private static string NoticeText(string latest)
    {
        bool vcc = BManagerDistribution.Type == BManagerDistribution.DistributionType.Vcc;
        return BManagerL10n.TrUpdate(vcc ? "update.vcc" : "update.booth", latest);
    }

    private static void Message(string text)
    {
        EditorUtility.DisplayDialog(BManagerL10n.TrUpdate("update.title"), text, BManagerL10n.TrUpdate("update.ok"));
    }

    /// <summary>B-Manager ウィンドウ上部の通知バー。案内すべき新版が無ければ何も描かない。</summary>
    public static void DrawNoticeBar()
    {
        if (_barDismissed) return;
        string latest = EditorPrefs.GetString(PREF_LATEST, "");
        if (!IsNewer(latest, BManagerDistribution.CurrentVersion)) return;
        if (EditorPrefs.GetString(PREF_SKIP, "") == latest) return;

        bool vcc = BManagerDistribution.Type == BManagerDistribution.DistributionType.Vcc;
        EditorGUILayout.HelpBox(NoticeText(latest), MessageType.Info);
        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (!vcc && GUILayout.Button(BManagerL10n.TrUpdate("update.download"), EditorStyles.miniButton))
            Application.OpenURL(BManagerVersion.BoothUrl);
        if (GUILayout.Button(BManagerL10n.TrUpdate("update.skip"), EditorStyles.miniButton))
            EditorPrefs.SetString(PREF_SKIP, latest);
        if (GUILayout.Button(BManagerL10n.TrUpdate("update.close"), EditorStyles.miniButton))
            _barDismissed = true;
        EditorGUILayout.EndHorizontal();
    }

    // ═══════════════════════════════════════════════════════════
    //  バージョン解釈（major.minor.patch のみ。プレリリース表記などは無視する）
    // ═══════════════════════════════════════════════════════════

    private static readonly Regex LISTING_VERSION =
        new Regex("\"version\"\\s*:\\s*\"(\\d+\\.\\d+\\.\\d+)\"");

    /// <summary>VPM リスティング JSON に載っている最大の版。読めなければ null。</summary>
    public static string LatestFromListing(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        Version best = null;
        foreach (Match m in LISTING_VERSION.Matches(json))
        {
            Version v;
            if (TryParse(m.Groups[1].Value, out v) && (best == null || v > best)) best = v;
        }
        return best == null ? null : best.ToString(3);
    }

    /// <summary>a が b より新しいときだけ true。どちらかが解釈できなければ false（通知しない）。</summary>
    public static bool IsNewer(string a, string b)
    {
        Version va, vb;
        return TryParse(a, out va) && TryParse(b, out vb) && va > vb;
    }

    private static bool TryParse(string s, out Version v)
    {
        v = null;
        return s != null && Regex.IsMatch(s, "^\\d+\\.\\d+\\.\\d+$") && Version.TryParse(s, out v);
    }
}
