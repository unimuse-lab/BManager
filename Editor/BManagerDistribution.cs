/// <summary>
/// 導入形態（VCC / unitypackage）の判定。形態で挙動を変えるときは必ずここを通す。
/// </summary>
public static class BManagerDistribution
{
    public enum DistributionType { Vcc, UnityPackage }

    private static bool _resolved;
    private static UnityEditor.PackageManager.PackageInfo _package;

    /// <summary>Packages/ 配下の UPM パッケージなら情報が返る。Assets/ 配下に展開された unitypackage 版では null。</summary>
    private static UnityEditor.PackageManager.PackageInfo Package
    {
        get
        {
            if (!_resolved)
            {
                _package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(BManagerDistribution).Assembly);
                _resolved = true;
            }
            return _package;
        }
    }

    public static DistributionType Type
    {
        get { return Package != null ? DistributionType.Vcc : DistributionType.UnityPackage; }
    }

    /// <summary>
    /// B-Manager 自身が入っているフォルダ（例: Assets/UniMuse.lab/B-Manager）。
    /// このスクリプト（&lt;root&gt;/Editor/BManagerDistribution.cs）の位置から求める。見つからなければ空文字。
    /// </summary>
    public static string InstallFolder
    {
        get
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets("BManagerDistribution t:MonoScript");
            foreach (string g in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(g);
                if (!path.EndsWith("/Editor/BManagerDistribution.cs")) continue;
                return path.Substring(0, path.Length - "/Editor/BManagerDistribution.cs".Length);
            }
            return "";
        }
    }

    /// <summary>現在版。VCC 版は package.json、unitypackage 版は BManagerVersion.Current。</summary>
    public static string CurrentVersion
    {
        get { return Package != null ? Package.version : BManagerVersion.Current; }
    }
}
