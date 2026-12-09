"""BOOTH 配布用の unitypackage と zip をローカルで作る。

使い方（どこからでも）: python "Tools~/build_release.py"
出力（版は package.json から）:
  _配布物/リリース/vX.Y.Z/BManager_vX.Y.Z.zip           … BOOTH にアップロードするファイル
  _配布物/リリース/vX.Y.Z/BManager_vX.Y.Z.unitypackage  … 動作確認用（zip の中身と同じもの）
zip の中身:
  BManager_vX.Y.Z/00_はじめにお読みください.txt
  BManager_vX.Y.Z/01_unitypackage版/BManager_vX.Y.Z.unitypackage
  BManager_vX.Y.Z/02_VCC版/VCCにB-Managerを追加.url
  BManager_vX.Y.Z/LICENSE.txt
手順書の文面は Tools~/booth/ にある（{version} が版に置き換わる）。

unitypackage の展開先は Assets/UniMuse.lab/B-Manager/。GUID はリポジトリの .meta をそのまま使うので、
VCC 版と unitypackage 版で常に同じになる。
Tools~ は末尾が ~ なので Unity には読み込まれない（配布物にも入らない）。
"""
import gzip
import io
import json
import os
import re
import subprocess
import sys
import tarfile
import time
import zipfile

INSTALL_ROOT = "Assets/UniMuse.lab/B-Manager"
# 展開先フォルダ自体の GUID。上書き更新のたびに同じフォルダとして扱われるよう固定する。
INSTALL_ROOT_GUID = "5f0c1b9e8a7d4c2f9b3e6a1d4c7f2e80"
# unitypackage 版には不要（VCC 版の判定と現在版の取得にだけ使う）
EXCLUDE = {"package.json"}

FOLDER_META = (
    "fileFormatVersion: 2\nguid: {}\nfolderAsset: yes\nDefaultImporter:\n"
    "  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
)


def tracked_files():
    # コミット前の新規ファイルも含める（.gitignore / exclude で除外したものは入れない）
    out = subprocess.run(["git", "ls-files", "-z", "-co", "--exclude-standard"],
                         check=True, capture_output=True).stdout
    return [p for p in out.decode("utf-8").split("\0") if p and os.path.exists(p)]


def checked_version():
    """package.json と BManagerVersion.Current が一致していれば、その版を返す。"""
    with open("package.json", encoding="utf-8") as f:
        version = json.load(f)["version"]
    with open("Editor/BManagerVersion.cs", encoding="utf-8") as f:
        m = re.search(r'Current\s*=\s*"([^"]+)"', f.read())
    if not m or m.group(1) != version:
        raise SystemExit("版がずれています: package.json={} / BManagerVersion.Current={}".format(
            version, m.group(1) if m else "?"))
    return version


def guid_of(meta_path):
    with open(meta_path, encoding="utf-8") as f:
        for line in f:
            if line.startswith("guid:"):
                return line.split(":", 1)[1].strip()
    raise SystemExit("guid がありません: " + meta_path)


# Unity は GUID ごとのディレクトリ項目と更新日時が無いアーカイブを黙って無視するので、Unity 製と同じ形にする
NOW = int(time.time())


def add_dir(tar, name):
    info = tarfile.TarInfo(name + "/")
    info.type = tarfile.DIRTYPE
    info.mode = 0o777
    info.mtime = NOW
    tar.addfile(info)


def add(tar, name, data):
    info = tarfile.TarInfo(name)
    info.size = len(data)
    info.mode = 0o777
    info.mtime = NOW
    tar.addfile(info, io.BytesIO(data))


def build_unitypackage(output):
    # . 始まり（.github 等）、~ 終わり（Tools~ 等）、_配布物 は Unity に入れない
    files = [p for p in tracked_files()
             if not p.startswith(".") and not p.split("/")[0].endswith("~") and not p.startswith("_")]
    metas = {p for p in files if p.endswith(".meta")}
    assets = [p for p in files if not p.endswith(".meta")]

    # .meta の無いファイルがあると VCC 版で GUID がランダムになるので、ビルドを止める
    missing = [p for p in assets if p + ".meta" not in metas]
    if missing:
        raise SystemExit(".meta がコミットされていません: " + ", ".join(missing))

    entries = []
    for meta in sorted(metas):
        path = meta[: -len(".meta")]
        if path in EXCLUDE or path.split("/")[0] in EXCLUDE:
            continue
        entries.append((path, guid_of(meta)))

    guids = [g for _, g in entries] + [INSTALL_ROOT_GUID]
    if len(set(guids)) != len(guids):
        raise SystemExit("GUID が重複しています")

    # gzip ヘッダーにファイル名が入ると Unity は何も言わずにインポートしない（2022.3 で確認）。
    # tarfile の "w:gz" は必ずファイル名を書くので、gzip は自分で名前なしで包む。
    with open(output, "wb") as raw, \
            gzip.GzipFile(filename="", mode="wb", fileobj=raw, mtime=NOW) as gz, \
            tarfile.open(fileobj=gz, mode="w", format=tarfile.GNU_FORMAT) as tar:
        add_dir(tar, INSTALL_ROOT_GUID)
        add(tar, INSTALL_ROOT_GUID + "/asset.meta", FOLDER_META.format(INSTALL_ROOT_GUID).encode())
        add(tar, INSTALL_ROOT_GUID + "/pathname", INSTALL_ROOT.encode())
        for path, guid in entries:
            add_dir(tar, guid)
            if os.path.isfile(path):
                with open(path, "rb") as f:
                    add(tar, guid + "/asset", f.read())
            with open(path + ".meta", "rb") as f:
                add(tar, guid + "/asset.meta", f.read())
            add(tar, guid + "/pathname", (INSTALL_ROOT + "/" + path).encode("utf-8"))

    print("wrote {} ({} assets)".format(output, len(entries)))


def windows_text(text):
    """メモ帳などで確実に読めるよう、CRLF・BOM 付き UTF-8 にする。"""
    return text.replace("\r\n", "\n").replace("\n", "\r\n").encode("utf-8-sig")


def build_zip(output, unitypackage, version):
    top = "BManager_v{}/".format(version)
    with open("Tools~/booth/00_はじめにお読みください.txt", encoding="utf-8") as f:
        readme = f.read().replace("{version}", version)
    with open("LICENSE", encoding="utf-8") as f:
        license_text = f.read()

    with zipfile.ZipFile(output, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr(top + "00_はじめにお読みください.txt", windows_text(readme))
        z.write(unitypackage, top + "01_unitypackage版/" + os.path.basename(unitypackage))
        z.write("Tools~/booth/VCCにB-Managerを追加.url", top + "02_VCC版/VCCにB-Managerを追加.url")
        z.writestr(top + "LICENSE.txt", windows_text(license_text))
    print("wrote " + output)


if __name__ == "__main__":
    # どこから実行してもリポジトリ直下を基準にする
    os.chdir(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    v = checked_version()
    out_dir = "_配布物/リリース/v" + v
    os.makedirs(out_dir, exist_ok=True)
    package = "{}/BManager_v{}.unitypackage".format(out_dir, v)
    build_unitypackage(package)
    build_zip("{}/BManager_v{}.zip".format(out_dir, v), package, v)
