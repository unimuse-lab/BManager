using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 保存データ（.asset）が BManagerData スクリプトを見失った状態を直す。
///
/// 【なぜ必要か】
/// 1.4.0 までは .meta を配布していなかったため、BManagerData.cs の GUID が
/// 導入したプロジェクトごとにランダムだった。GUID を固定した版へ更新したときや、
/// VCC 版と unitypackage 版を切り替えたときに、既存データが「スクリプトが見つからない」状態になる。
/// 参照先の GUID がどこにも存在しないデータに限り、現在の BManagerData の GUID へ書き換える。
/// </summary>
public static class BManagerScriptRepair
{
    private static readonly Regex SCRIPT_REF =
        new Regex(@"m_Script: \{fileID: 11500000, guid: ([0-9a-f]{32}), type: 3\}");

    [InitializeOnLoadMethod]
    private static void Schedule()
    {
        if (SessionState.GetBool("BManager_ScriptRepairDone", false)) return;
        SessionState.SetBool("BManager_ScriptRepairDone", true);
        EditorApplication.delayCall += Repair;
    }

    private static void Repair()
    {
        string dir = BManagerPaths.ToAbsolute(BManagerPaths.SAVE_PATH);
        if (!Directory.Exists(dir)) return;

        var tmp = ScriptableObject.CreateInstance<BManagerData>();
        string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(tmp)));
        Object.DestroyImmediate(tmp);
        if (string.IsNullOrEmpty(guid)) return;

        int fixedCount = 0;
        foreach (string file in Directory.GetFiles(dir, "*.asset", SearchOption.TopDirectoryOnly))
        {
            string text = File.ReadAllText(file);
            // B-Manager のデータだけを対象にする（BManagerData 固有のフィールドで判定）
            if (!text.Contains("\n  itemUrl:") || !text.Contains("\n  linkedAsset:")) continue;

            Match m = SCRIPT_REF.Match(text);
            if (!m.Success) continue;
            string old = m.Groups[1].Value;
            if (old == guid) continue;
            // 参照先が今も存在するなら別のスクリプトを指しているので触らない
            if (!string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(old))) continue;

            File.WriteAllText(file, text.Replace(m.Value, m.Value.Replace(old, guid)));
            fixedCount++;
        }

        if (fixedCount == 0) return;
        AssetDatabase.ImportAsset(BManagerPaths.SAVE_PATH, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        BManagerRegistry.Invalidate();
        Debug.Log("[B-Manager] Reconnected " + fixedCount + " data file(s) to the BManagerData script.");
    }
}
