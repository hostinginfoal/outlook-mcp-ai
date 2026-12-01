"""Compila InfoalMcpAi.dll e InfoalMcpAi-Setup.exe para Microsoft Outlook Clásico
usando el compilador csc.exe integrado en Windows (.NET Framework 4.x),
y genera opcionalmente updates.json + página de descarga para GitHub Pages.
"""

from __future__ import annotations

import argparse
import hashlib
import html
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT_DIR = Path(__file__).resolve().parent.parent
SRC_DIR = ROOT_DIR / "src"
INSTALLER_DIR = ROOT_DIR / "installer"
DIST_DIR = ROOT_DIR / "dist"
OUT_DLL = DIST_DIR / "InfoalMcpAi.dll"
OUT_SETUP = DIST_DIR / "InfoalMcpAi-Setup.exe"
DEFAULT_REPO = "hostinginfoal/outlook-mcp-ai"

CSC_CANDIDATES = [
    Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
    Path(r"C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"),
]


def find_csc() -> Path:
    for p in CSC_CANDIDATES:
        if p.is_file():
            return p
    raise FileNotFoundError("No se encontró csc.exe de .NET Framework 4.x en C:\\Windows\\Microsoft.NET.")


def read_build_version() -> tuple[str, str]:
    build_info = (SRC_DIR / "BuildInfo.cs").read_text(encoding="utf-8")
    ver_m = re.search(r'Version\s*=\s*"([^"]+)"', build_info)
    asm_m = re.search(r'AssemblyVersionFourPart\s*=\s*"([^"]+)"', build_info)
    if not ver_m or not asm_m:
        raise ValueError("No se pudo leer Version / AssemblyVersionFourPart de src/BuildInfo.cs")
    return ver_m.group(1), asm_m.group(1)


def compute_sha256(file_path: Path) -> str:
    h = hashlib.sha256()
    with file_path.open("rb") as fh:
        for chunk in iter(lambda: fh.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def run_csc(csc_path: Path, args: list[str]) -> None:
    cmd = [str(csc_path), "/nologo", "/utf8output", "/optimize+", "/warnaserror-"] + args
    proc = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if proc.returncode != 0:
        raise RuntimeError(f"Error de compilación C#:\n{proc.stdout}\n{proc.stderr}".strip())
    if proc.stdout.strip():
        print(proc.stdout.strip())


def build_all() -> tuple[Path, Path]:
    csc = find_csc()
    fx_dir = csc.parent
    DIST_DIR.mkdir(parents=True, exist_ok=True)

    refs = [
        f"/r:{fx_dir / 'System.dll'}",
        f"/r:{fx_dir / 'System.Core.dll'}",
        f"/r:{fx_dir / 'System.Drawing.dll'}",
        f"/r:{fx_dir / 'System.Net.Http.dll'}",
        f"/r:{fx_dir / 'System.Web.Extensions.dll'}",
        f"/r:{fx_dir / 'System.Windows.Forms.dll'}",
        f"/r:{fx_dir / 'System.Xml.dll'}",
        f"/r:{fx_dir / 'Microsoft.CSharp.dll'}",
    ]

    dll_sources = sorted(str(p) for p in SRC_DIR.rglob("*.cs")) + [
        str(INSTALLER_DIR / "RegistryInstaller.cs")
    ]
    run_csc(
        csc,
        [
            "/target:library",
            "/platform:anycpu",
            f"/out:{OUT_DLL}",
            *refs,
            *dll_sources,
        ],
    )

    setup_refs = [
        f"/r:{fx_dir / 'System.dll'}",
        f"/r:{fx_dir / 'System.Core.dll'}",
        f"/r:{fx_dir / 'System.Drawing.dll'}",
        f"/r:{fx_dir / 'System.Windows.Forms.dll'}",
    ]
    setup_sources = [
        str(SRC_DIR / "BuildInfo.cs"),
        str(INSTALLER_DIR / "RegistryInstaller.cs"),
        str(INSTALLER_DIR / "InstallerProgram.cs"),
    ]
    run_csc(
        csc,
        [
            "/target:winexe",
            "/platform:anycpu",
            f"/out:{OUT_SETUP}",
            f"/resource:{OUT_DLL},InfoalMcpAi.dll",
            *setup_refs,
            *setup_sources,
        ],
    )

    version, _ = read_build_version()
    dll_hash = compute_sha256(OUT_DLL)
    setup_hash = compute_sha256(OUT_SETUP)
    print(f"[OK] Compilado InfoalMcpAi.dll v{version} ({OUT_DLL.stat().st_size} bytes, sha256={dll_hash})")
    print(f"[OK] Compilado InfoalMcpAi-Setup.exe v{version} ({OUT_SETUP.stat().st_size} bytes, sha256={setup_hash})")
    return OUT_DLL, OUT_SETUP


def generate_updates_manifest(
    version: str,
    asm_version: str,
    dll_hash: str,
    setup_hash: str,
    repo: str = DEFAULT_REPO,
    tag: str | None = None,
) -> dict:
    if tag:
        clean_tag = tag[1:] if tag.startswith("v") else tag
        if clean_tag != version:
            raise ValueError(f"El tag '{tag}' no coincide con Version '{version}' en BuildInfo.cs")
    release_tag = tag or f"v{version}"
    return {
        "version": version,
        "assembly_version": asm_version,
        "dll_url": f"https://github.com/{repo}/releases/download/{release_tag}/InfoalMcpAi.dll",
        "dll_sha256": f"sha256:{dll_hash}",
        "setup_url": f"https://github.com/{repo}/releases/download/{release_tag}/InfoalMcpAi-Setup.exe",
        "setup_sha256": f"sha256:{setup_hash}",
    }


def write_pages_site(site_dir: Path, updates_data: dict, repo: str = DEFAULT_REPO) -> None:
    site_dir.mkdir(parents=True, exist_ok=True)
    (site_dir / "updates.json").write_text(
        json.dumps(updates_data, indent=2, ensure_ascii=False) + "\n",
        encoding="utf-8",
    )
    version = html.escape(str(updates_data["version"]))
    setup_hash = html.escape(str(updates_data.get("setup_sha256", "")).replace("sha256:", ""))
    escaped_repo = html.escape(repo)
    download_url = f"https://github.com/{escaped_repo}/releases/latest/download/InfoalMcpAi-Setup.exe"
    repo_url = f"https://github.com/{escaped_repo}"

    index_html = f"""<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Infoal MCP AI — Add-in para Microsoft Outlook</title>
  <style>
    body {{ font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif; background: #f1f5f9; color: #0f172a; margin: 0; padding: 32px 16px; }}
    .card {{ max-width: 680px; margin: 0 auto; background: #fff; border: 1px solid #cbd5e1; border-radius: 14px; padding: 28px; box-shadow: 0 8px 24px rgba(15,23,42,.06); }}
    h1 {{ margin-top: 0; font-size: 24px; }}
    .badge {{ display: inline-block; background: #dbeafe; color: #1e40af; padding: 4px 10px; border-radius: 999px; font-weight: 600; font-size: 13px; }}
    .btn {{ display: inline-block; margin: 18px 0; background: #2563eb; color: #fff; text-decoration: none; font-weight: 600; padding: 12px 20px; border-radius: 10px; }}
    ol {{ padding-left: 20px; line-height: 1.7; }}
    code {{ background: #f8fafc; padding: 2px 6px; border-radius: 6px; font-size: 12px; word-break: break-all; }}
    .muted {{ color: #475569; font-size: 13px; }}
  </style>
</head>
<body>
  <main class="card">
    <span class="badge">Versión {version} · Outlook de escritorio (IMAP / POP3 / Exchange)</span>
    <h1>Infoal MCP AI para Microsoft Outlook</h1>
    <p>Complemento para Outlook Clásico en Windows conectado directamente a tu servidor MCP y a Claude, Gemini u OpenAI, sin requerir permisos de administrador.</p>
    <a class="btn" href="{download_url}">Descargar InfoalMcpAi-Setup.exe (v{version})</a>
    <h2>Cómo instalarlo en 3 pasos</h2>
    <ol>
      <li>Descarga y ejecuta <code>InfoalMcpAi-Setup.exe</code> <em>(si Windows SmartScreen muestra el aviso azul de editor desconocido, pulsa <strong>Más información → Ejecutar de todas formas</strong>)</em>.</li>
      <li>Pulsa <strong>Instalar / Actualizar en Outlook</strong> y configura tu URL MCP y tu API Key de IA.</li>
      <li>Abre o reinicia Microsoft Outlook: verás el grupo <strong>Infoal MCP</strong> en la cinta de opciones.</li>
    </ol>
    <p class="muted">SHA-256 Setup: <code>{setup_hash}</code></p>
    <p class="muted">Repositorio: <a href="{repo_url}">{repo_url}</a> · Actualizaciones: <a href="updates.json">updates.json</a></p>
  </main>
</body>
</html>
"""
    (site_dir / "index.html").write_text(index_html, encoding="utf-8")


def render_site_from_updates_json(
    updates_json_path: Path,
    site_dir: Path,
    repo: str = DEFAULT_REPO,
) -> None:
    updates_data = json.loads(updates_json_path.read_text(encoding="utf-8"))
    write_pages_site(site_dir, updates_data, repo=repo)


def main() -> None:
    parser = argparse.ArgumentParser(description="Compila el complemento Infoal MCP AI para Outlook.")
    parser.add_argument("--repo", default=DEFAULT_REPO)
    parser.add_argument("--tag", default=None)
    parser.add_argument("--updates-json", type=Path, default=None)
    parser.add_argument("--from-updates-json", type=Path, default=None)
    parser.add_argument("--site-dir", type=Path, default=None)
    args = parser.parse_args()

    if args.from_updates_json:
        target_site = args.site_dir or (ROOT_DIR / "site")
        render_site_from_updates_json(args.from_updates_json, target_site, repo=args.repo)
        print(f"[OK] Sitio Pages generado desde {args.from_updates_json} en: {target_site}")
        return

    out_dll, out_setup = build_all()
    if args.updates_json or args.site_dir:
        version, asm_ver = read_build_version()
        updates = generate_updates_manifest(
            version=version,
            asm_version=asm_ver,
            dll_hash=compute_sha256(out_dll),
            setup_hash=compute_sha256(out_setup),
            repo=args.repo,
            tag=args.tag,
        )
        if args.updates_json:
            args.updates_json.parent.mkdir(parents=True, exist_ok=True)
            args.updates_json.write_text(json.dumps(updates, indent=2) + "\n", encoding="utf-8")
        if args.site_dir:
            write_pages_site(args.site_dir, updates, repo=args.repo)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"[ERROR] {exc}", file=sys.stderr)
        sys.exit(1)
