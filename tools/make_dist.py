"""สร้างโฟลเดอร์และ zip แยกตามระบบปฏิบัติการไว้ส่งให้เพื่อน

    python tools/make_dist.py

ผลลัพธ์ใน dist/:
    LinguaChat-Windows/  LinguaChat-Windows.zip
    LinguaChat-Mac/      LinguaChat-Mac.zip
    LinguaChat-Linux/    LinguaChat-Linux.zip

แต่ละชุด = โค้ดทั้งโปรเจค + ไฟล์เปิดโปรแกรมของ OS นั้น (จาก launchers/<os>/)
zip ตั้งสิทธิ์ executable ให้ไฟล์ .sh / .command จึงเปิดบน Mac/Linux ได้ทันทีหลังแตกไฟล์
"""
import shutil
import stat
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DIST = ROOT / "dist"
SKIP_DIRS = {"bin", "obj", "node_modules", "uploads", ".vs", ".git", ".claude", "dist", "launchers", "tools"}
TARGETS = {"Windows": "windows", "Mac": "mac", "Linux": "linux"}
EXECUTABLE = {".sh", ".command"}


def project_files():
    for path in sorted(ROOT.rglob("*")):
        rel = path.relative_to(ROOT)
        if any(part in SKIP_DIRS for part in rel.parts) or not path.is_file():
            continue
        if path.suffix == ".user":
            continue
        yield rel, path


def normalize(path: Path):
    """.bat ต้องเป็น CRLF, .sh/.command ต้องเป็น LF ไม่งั้นรันไม่ได้"""
    if path.suffix == ".bat":
        text = path.read_bytes().replace(b"\r\n", b"\n").replace(b"\n", b"\r\n")
        path.write_bytes(text)
    elif path.suffix in EXECUTABLE:
        path.write_bytes(path.read_bytes().replace(b"\r\n", b"\n"))


def write_zip(folder: Path, zip_path: Path, top: str):
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
        for path in sorted(folder.rglob("*")):
            arc = f"{top}/{path.relative_to(folder).as_posix()}"
            if path.is_dir():
                info = zipfile.ZipInfo(arc + "/")
                info.create_system = 3  # Unix: ให้ unzip บน Mac/Linux อ่านสิทธิ์ไฟล์
                info.external_attr = (stat.S_IFDIR | 0o755) << 16 | 0x10
                z.writestr(info, b"")
            else:
                info = zipfile.ZipInfo.from_file(path, arc)
                info.create_system = 3
                mode = 0o755 if path.suffix in EXECUTABLE else 0o644
                info.external_attr = (stat.S_IFREG | mode) << 16
                info.compress_type = zipfile.ZIP_DEFLATED
                z.writestr(info, path.read_bytes())


def main():
    if not (ROOT / "backend/LinguaChat.Api/wwwroot/index.html").exists():
        sys.exit("ยังไม่ได้ build หน้าเว็บ: cd frontend && npm install && npm run build")

    DIST.mkdir(exist_ok=True)
    files = list(project_files())
    for name, launcher_dir in TARGETS.items():
        out = DIST / f"LinguaChat-{name}"
        if out.exists():
            shutil.rmtree(out)
        for rel, src in files:
            dst = out / rel
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(src, dst)
        for src in (ROOT / "launchers" / launcher_dir).iterdir():
            dst = out / src.name
            shutil.copy2(src, dst)
            normalize(dst)

        zip_path = DIST / f"LinguaChat-{name}.zip"
        zip_path.unlink(missing_ok=True)
        write_zip(out, zip_path, "LinguaChat")
        print(f"{zip_path.name:28} {zip_path.stat().st_size / 1024:6.0f} KB   {out.name}/")


if __name__ == "__main__":
    main()
