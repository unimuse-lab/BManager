using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// フォルダの移動・リネームへの追従。
///
/// 紐づけ（linkedAsset）とハイライトは GUID で持っているので、次の場合は何もしなくても付いていく。
///   ・紐づけフォルダ自体の移動 / リネーム
///   ・その親フォルダの移動（紐づけフォルダごと動く）
///   ・紐づけフォルダの中での移動 / リネーム（中身の整理）
/// ここで扱うのは、GUID だけでは判断できない次の場合。
///   ・バックアップの linkedAssetPath が古いパスのまま残る → 移動先で控えを書き直す
///   ・紐づけフォルダの中にあったフォルダが外へ出された → 紐づけ先をそちらへ変えるかユーザーに確認する
///     （中身だけを別の場所へ整理し直した、という操作によくある）
/// 確認しない場合:
///   ・出されたフォルダ自体が別のアイテムとして登録済み（それ自体が独立したアイテム）
///   ・紐づけフォルダが削除済み（既存の「リンク切れ → 再リンク」で扱う）
///   ・バッチモード、または設定で確認を切っているとき
/// </summary>
public class BManagerMoveTracker : AssetPostprocessor
{
    public const string PREF_ASK_ON_MOVE_OUT = "BManager_AskOnSubfolderMoveOut";

    public static bool AskOnMoveOut
    {
        get { return EditorPrefs.GetBool(PREF_ASK_ON_MOVE_OUT, true); }
        set { EditorPrefs.SetBool(PREF_ASK_ON_MOVE_OUT, value); }
    }

    private struct MoveOut
    {
        public BManagerData data;
        public string from;
        public string to;
    }

    private static readonly List<MoveOut> _pending = new List<MoveOut>();

    private static void OnPostprocessAllAssets(
        string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
    {
        if (movedAssets.Length == 0) return;

        // 移動前パス → 移動後パス
        var newPathOf = new Dictionary<string, string>();
        for (int i = 0; i < movedAssets.Length; i++) newPathOf[movedFromAssetPaths[i]] = movedAssets[i];

        foreach (BManagerData data in BManagerRegistry.All())
        {
            if (data == null || data.linkedAsset == null) continue;
            string linkNow = AssetDatabase.GetAssetPath(data.linkedAsset);
            if (string.IsNullOrEmpty(linkNow)) continue;

            // 紐づけフォルダ自体が（親ごと含めて）動いたなら、控えのパスを書き直す
            string linkBefore = linkNow;
            foreach (var kv in newPathOf)
                if (kv.Value == linkNow) { linkBefore = kv.Key; BManagerBackup.WriteBackup(data); break; }

            if (!AskOnMoveOut || Application.isBatchMode || !AssetDatabase.IsValidFolder(linkNow)) continue;

            foreach (var kv in newPathOf)
            {
                string from = kv.Key, to = kv.Value;
                bool wasInside = from.StartsWith(linkBefore + "/");
                bool isInside  = to.StartsWith(linkNow + "/");
                if (!wasInside || isInside || !AssetDatabase.IsValidFolder(to)) continue;
                // 中のフォルダごと動いた場合は、一番上のフォルダについてだけ確認する
                if (ParentAlsoMoved(from, linkBefore, newPathOf)) continue;
                if (BManagerRegistry.FindByPath(to) != null) continue;

                _pending.Add(new MoveOut { data = data, from = from, to = to });
            }
        }

        // インポート処理の最中にダイアログを出すと Unity が不安定になるので、処理後に回す
        if (_pending.Count > 0)
        {
            EditorApplication.delayCall -= AskPending;
            EditorApplication.delayCall += AskPending;
        }
    }

    private static bool ParentAlsoMoved(string from, string linkBefore, Dictionary<string, string> newPathOf)
    {
        for (string p = ParentOf(from); p.Length > linkBefore.Length; p = ParentOf(p))
            if (newPathOf.ContainsKey(p)) return true;
        return false;
    }

    private static string ParentOf(string path)
    {
        int slash = path.LastIndexOf('/');
        return slash < 0 ? "" : path.Substring(0, slash);
    }

    private static void AskPending()
    {
        var items = new List<MoveOut>(_pending);
        _pending.Clear();
        var relinked = new HashSet<BManagerData>();

        foreach (MoveOut m in items)
        {
            // 同じアイテムで既に紐づけ先を変えた後は、残りの候補は聞かない
            if (m.data == null || relinked.Contains(m.data) || !AskOnMoveOut) continue;
            if (!AssetDatabase.IsValidFolder(m.to)) continue;

            string linkPath = AssetDatabase.GetAssetPath(m.data.linkedAsset);
            string message = BManagerL10n.Tr("move.out.message", m.data.itemName, m.from, m.to);
            if (IsEmptyFolder(linkPath)) message += "\n\n" + BManagerL10n.Tr("move.out.empty", linkPath);

            // 0 = 変更、1 = そのまま（× で閉じた場合もこれ）、2 = 今後確認しない
            int r = EditorUtility.DisplayDialogComplex(
                BManagerL10n.Tr("move.out.title"), message,
                BManagerL10n.Tr("move.out.relink"),
                BManagerL10n.Tr("move.out.keep"),
                BManagerL10n.Tr("move.out.never"));

            if (r == 2) { AskOnMoveOut = false; break; }
            if (r != 0) continue;

            Relink(m.data, m.to);
            relinked.Add(m.data);
        }
    }

    private static void Relink(BManagerData data, string newPath)
    {
        Object target = AssetDatabase.LoadMainAssetAtPath(newPath);
        if (target == null) return;

        string oldGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data.linkedAsset));
        Undo.RecordObject(data, "B-Manager Relink");
        data.linkedAsset = target;
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);

        BManagerRegistry.Invalidate();
        BManagerBackup.WriteBackup(data);

        // 元のフォルダがハイライト中なら、新しい紐づけ先に付け替える
        if (System.Array.IndexOf(BManagerHighlight.GetGuids(), oldGuid) >= 0)
            BManagerHighlight.Set(newPath, newPath);
    }

    /// <summary>.meta 以外のファイルもサブフォルダも無ければ空とみなす。</summary>
    private static bool IsEmptyFolder(string assetPath)
    {
        if (!AssetDatabase.IsValidFolder(assetPath)) return false;
        string abs = BManagerPaths.ToAbsolute(assetPath);
        if (System.IO.Directory.GetDirectories(abs).Length > 0) return false;
        foreach (string f in System.IO.Directory.GetFiles(abs))
            if (!f.EndsWith(".meta")) return false;
        return true;
    }
}
