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
import shutil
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

    logo_src = ROOT_DIR / "assets" / "logo.png"
    if logo_src.is_file():
        shutil.copy2(logo_src, site_dir / "logo.png")

    version = html.escape(str(updates_data["version"]))
    setup_hash = html.escape(str(updates_data.get("setup_sha256", "")).replace("sha256:", ""))
    escaped_repo = html.escape(repo)
    download_url = f"https://github.com/{escaped_repo}/releases/latest/download/InfoalMcpAi-Setup.exe"
    repo_url = f"https://github.com/{escaped_repo}"
    blog_url = "https://hosting.infoal.com/blog/inteligencia-artificial/plugin-ia-thunderbird-responder-correos-imap-claude-gemini-chatgpt-mcp"

    index_html = f"""<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Infoal MCP AI para Microsoft Outlook — Infoal Cloud &amp; Hosting</title>
  <link rel="preconnect" href="https://fonts.googleapis.com">
  <link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
  <link href="https://fonts.googleapis.com/css2?family=Manrope:wght@400;500;600;700;800&family=Sora:wght@600;700;800&display=swap" rel="stylesheet">
  <style>
    *, *::before, *::after {{ box-sizing: border-box; }}
    body {{
      margin: 0;
      font-family: "Manrope", -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif;
      color: #334155;
      background: #ffffff;
      line-height: 1.7;
    }}
    h1, h2, h3 {{
      font-family: "Sora", "Manrope", sans-serif;
      color: #0f172a;
      margin-top: 0;
    }}
    .navbar {{
      position: sticky;
      top: 0;
      z-index: 100;
      background: #ffffff;
      box-shadow: 0 4px 20px rgba(0, 0, 0, 0.05);
      border-bottom: 1px solid #f1f5f9;
    }}
    .navbar-inner {{
      max-width: 1200px;
      margin: 0 auto;
      padding: 0 24px;
      height: 84px;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 16px;
    }}
    .brand-link {{ display: inline-flex; align-items: center; text-decoration: none; }}
    .brand-logo {{ height: 44px; width: auto; display: block; }}
    .nav-links {{ display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }}
    .nav-pill {{
      height: 38px;
      padding: 0 16px;
      border-radius: 999px;
      background: #ffffff;
      border: 1.5px solid #e2e8f0;
      color: #1e293b;
      font-size: 13.5px;
      font-weight: 700;
      text-decoration: none;
      display: inline-flex;
      align-items: center;
      transition: all 0.2s ease;
    }}
    .nav-pill:hover {{
      border-color: #3569b2;
      color: #3569b2;
      background: #f8fafc;
      transform: translateY(-1px);
    }}
    .nav-pill.active {{
      background: #eff6ff;
      border-color: #3569b2;
      color: #1e40af;
    }}
    .hero {{
      background: radial-gradient(circle at 22% 30%, #356689 0%, #1a364a 68%, #112534 100%);
      color: #ffffff;
      padding: 72px 24px 78px;
      position: relative;
      overflow: hidden;
    }}
    .hero::after {{
      content: "";
      position: absolute;
      right: -120px;
      top: -120px;
      width: 460px;
      height: 460px;
      background: radial-gradient(circle, rgba(27, 198, 203, 0.18) 0%, transparent 70%);
      pointer-events: none;
    }}
    .hero-inner {{ max-width: 1200px; margin: 0 auto; position: relative; z-index: 1; }}
    .badge-chip {{
      display: inline-block;
      background: #4285f4;
      color: #ffffff;
      font-size: 11px;
      font-weight: 800;
      letter-spacing: 1.4px;
      text-transform: uppercase;
      padding: 5px 14px;
      border-radius: 999px;
      margin-bottom: 18px;
    }}
    .hero h1 {{
      color: #ffffff;
      font-size: clamp(28px, 3.6vw, 46px);
      line-height: 1.22;
      margin-bottom: 18px;
      max-width: 780px;
    }}
    .hero-lead {{
      font-size: clamp(16px, 1.35vw, 19px);
      line-height: 1.65;
      color: rgba(255, 255, 255, 0.9);
      max-width: 700px;
      margin: 0 0 24px;
    }}
    .hero-meta {{
      display: flex;
      flex-wrap: wrap;
      gap: 12px 20px;
      margin-bottom: 30px;
      font-size: 14px;
      color: rgba(255, 255, 255, 0.85);
      font-weight: 600;
    }}
    .hero-meta span::before {{ content: "✓ "; color: #38bdf8; font-weight: 800; }}
    .cta-row {{ display: flex; flex-wrap: wrap; gap: 14px; align-items: center; }}
    .btn-primary {{
      display: inline-flex;
      align-items: center;
      gap: 10px;
      background: linear-gradient(90deg, #2563eb 0%, #0284c7 100%);
      color: #ffffff;
      text-decoration: none;
      font-weight: 800;
      font-size: 16px;
      padding: 15px 28px;
      border-radius: 999px;
      box-shadow: 0 10px 25px rgba(2, 132, 199, 0.35);
      border: 1px solid rgba(255, 255, 255, 0.2);
      transition: transform 0.18s ease, filter 0.18s ease;
    }}
    .btn-primary:hover {{ transform: translateY(-2px); filter: brightness(1.07); }}
    .btn-outline {{
      display: inline-flex;
      align-items: center;
      background: rgba(255, 255, 255, 0.1);
      color: #ffffff;
      text-decoration: none;
      font-weight: 700;
      font-size: 14.5px;
      padding: 14px 22px;
      border-radius: 999px;
      border: 1px solid rgba(255, 255, 255, 0.28);
      transition: background 0.2s ease;
    }}
    .btn-outline:hover {{ background: rgba(255, 255, 255, 0.2); }}
    .main-section {{ max-width: 1200px; margin: 0 auto; padding: 48px 24px 72px; }}
    .crumbs {{
      font-size: 14px;
      color: #64748b;
      margin-bottom: 30px;
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      align-items: center;
    }}
    .crumbs a {{ color: #4285f4; text-decoration: none; font-weight: 600; }}
    .crumbs a:hover {{ text-decoration: underline; }}
    .crumbs .cur {{ color: #1e293b; font-weight: 700; }}
    .steps-box {{
      background: #f8fafc;
      border: 1px solid #e2e8f0;
      border-left: 4px solid #4285f4;
      border-radius: 12px;
      padding: 28px 32px;
      margin-bottom: 42px;
      box-shadow: 0 4px 15px rgba(0, 0, 0, 0.02);
    }}
    .steps-box h2 {{ font-size: 22px; margin-bottom: 16px; }}
    .steps-box ol {{ margin: 0; padding-left: 22px; font-size: 16px; color: #334155; }}
    .steps-box li {{ margin-bottom: 12px; }}
    .steps-box li:last-child {{ margin-bottom: 0; }}
    code {{
      background: #e2e8f0;
      color: #0f172a;
      padding: 2px 7px;
      border-radius: 6px;
      font-size: 13.5px;
      word-break: break-all;
    }}
    .features-grid {{
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(290px, 1fr));
      gap: 24px;
      margin-bottom: 42px;
    }}
    .feature-card {{
      background: #ffffff;
      border: 1px solid #e2e8f0;
      border-bottom: 4px solid #3569b2;
      border-radius: 12px;
      padding: 26px;
      box-shadow: 0 10px 30px rgba(0, 0, 0, 0.05);
    }}
    .feature-card h3 {{ font-size: 18px; margin-bottom: 10px; }}
    .feature-card p {{ margin: 0; font-size: 15px; color: #475569; }}
    .tech-details {{
      background: #ffffff;
      border: 1px solid #e2e8f0;
      border-radius: 10px;
      padding: 14px 20px;
      font-size: 14px;
      color: #475569;
    }}
    .tech-details summary {{ font-weight: 700; color: #1e293b; cursor: pointer; }}
    .tech-details p {{ margin: 10px 0 0; }}
    .tech-details a {{ color: #2563eb; text-decoration: none; font-weight: 600; }}
    .footer {{ border-top: 1px solid #e2e8f0; background: #f8fafc; padding: 32px 24px; }}
    .footer-inner {{
      max-width: 1200px;
      margin: 0 auto;
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 16px;
      font-size: 14px;
      color: #64748b;
    }}
    .footer-inner a {{ color: #3569b2; text-decoration: none; font-weight: 600; }}
    @media (max-width: 640px) {{
      .navbar-inner {{ height: auto; padding: 14px 18px; flex-direction: column; align-items: flex-start; }}
      .brand-logo {{ height: 36px; }}
      .hero {{ padding: 48px 18px 56px; }}
      .steps-box {{ padding: 20px; }}
    }}
  </style>
</head>
<body>
  <header class="navbar">
    <div class="navbar-inner">
      <a class="brand-link" href="https://hosting.infoal.com">
        <img class="brand-logo" src="logo.png" alt="Infoal Cloud &amp; Hosting">
      </a>
      <nav class="nav-links">
        <a class="nav-pill" href="../thunderbird-mcp-ai/">Thunderbird</a>
        <a class="nav-pill active" href="./">Outlook</a>
        <a class="nav-pill" href="{blog_url}">Guía en el Blog</a>
        <a class="nav-pill" href="https://hosting.infoal.com">Infoal Hosting</a>
      </nav>
    </div>
  </header>

  <section class="hero">
    <div class="hero-inner">
      <span class="badge-chip">Complemento Oficial · Versión {version}</span>
      <h1>Infoal MCP AI para Microsoft Outlook</h1>
      <p class="hero-lead">
        Conecta tu Microsoft Outlook de escritorio (IMAP, POP3 y Exchange) directamente con el servidor MCP de tu empresa y con Claude, Gemini u OpenAI, sin requerir permisos de administrador.
      </p>
      <div class="hero-meta">
        <span>Outlook Clásico en Windows</span>
        <span>IMAP · POP3 · Exchange</span>
        <span>Claude · Gemini · OpenAI</span>
        <span>Actualización automática</span>
      </div>
      <div class="cta-row">
        <a class="btn-primary" href="{download_url}">Descargar para Outlook (v{version})</a>
        <a class="btn-outline" href="../thunderbird-mcp-ai/">¿Usas Mozilla Thunderbird? Ver versión Thunderbird →</a>
      </div>
    </div>
  </section>

  <main class="main-section">
    <div class="crumbs">
      <a href="https://hosting.infoal.com">Infoal</a>
      <span>›</span>
      <a href="{blog_url}">Inteligencia Artificial</a>
      <span>›</span>
      <span class="cur">Complemento para Microsoft Outlook</span>
    </div>

    <div class="steps-box">
      <h2>Cómo instalarlo en Outlook en 3 pasos</h2>
      <ol>
        <li>Descarga y ejecuta <code>InfoalMcpAi-Setup.exe</code> <em>(si Windows SmartScreen muestra un aviso azul de editor desconocido, pulsa <strong>Más información → Ejecutar de todas formas</strong>)</em>.</li>
        <li>Pulsa <strong>Instalar / Actualizar en Outlook</strong> y en la ventana de ajustes introduce la URL de tu servidor MCP, tu API Key de IA y carga tu modelo por defecto.</li>
        <li>Abre o reinicia <strong>Microsoft Outlook</strong> (versión clásica de escritorio): verás los botones de <strong>Infoal MCP</strong> en la cinta de opciones y las futuras versiones se actualizarán solas.</li>
      </ol>
    </div>

    <div class="features-grid">
      <article class="feature-card">
        <h3>Compatible con cuentas IMAP</h3>
        <p>Funciona nativamente sobre las cuentas IMAP y POP3 de tu hosting en Outlook de escritorio, además de cuentas Exchange, e importa/exporta el mismo JSON de ajustes que Thunderbird.</p>
      </article>
      <article class="feature-card">
        <h3>Conocimiento MCP en vivo</h3>
        <p>Consulta en tiempo real las herramientas de tu MCP antes de redactar cada borrador, respetando siempre tu firma de Outlook y el correo citado sin enviar nada automáticamente.</p>
      </article>
      <article class="feature-card">
        <h3>Aprende de tus correcciones</h3>
        <p>Corrige cualquier borrador desde la ventana de redacción o de respuesta en línea: el asistente reescribe el texto al instante y guarda el aprendizaje en tu MCP.</p>
      </article>
    </div>

    <details class="tech-details">
      <summary>Información técnica y suma de verificación (SHA-256)</summary>
      <p>Versión publicada: <strong>{version}</strong> · SHA-256 Setup: <code>{setup_hash}</code></p>
      <p>Repositorio público: <a href="{repo_url}">{repo_url}</a> · Manifiesto de auto-actualización: <a href="updates.json">updates.json</a></p>
    </details>
  </main>

  <footer class="footer">
    <div class="footer-inner">
      <span>© Infoal Cloud &amp; Hosting · Soluciones de Hosting, Cloud e Inteligencia Artificial</span>
      <span><a href="https://hosting.infoal.com">hosting.infoal.com</a> · <a href="{blog_url}">Documentación</a></span>
    </div>
  </footer>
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
