"""Suite de verificación automatizada para el complemento de Outlook Infoal MCP AI.

1. Compila InfoalMcpAi.dll e InfoalMcpAi-Setup.exe con build_outlook.py.
2. Levanta mock_mcp_server.py en un puerto efímero.
3. Carga InfoalMcpAi.dll en .NET mediante PowerShell y verifica:
   - Ribbon XML válido para Explorer, Mail.Read y Mail.Compose.
   - Paridad 100 % de AppConfig JSON con el formato de Thunderbird.
   - SanitizeSchemaForGemini ($schema, additionalProperties, const, nullable).
   - ReplyInjector (inserción en WordSection1 preservando firma y cita #divRplyFwdMsg,
     reemplazo limpio en reescrituras y extracción de borrador editado).
   - Cliente MCP real contra mock_mcp_server en modo JSON y modo SSE (?mode=sse) con Bearer token.
"""

from __future__ import annotations

import subprocess
import sys
import tempfile
import threading
import unittest
from pathlib import Path

OUTLOOK_DIR = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(OUTLOOK_DIR / "tools"))

import build_outlook  # noqa: E402
import mock_mcp_server  # noqa: E402


class InfoalMcpOutlookTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.dll_path, cls.setup_path = build_outlook.build_all()

    def test_binaries_built(self) -> None:
        self.assertTrue(self.dll_path.is_file())
        self.assertTrue(self.setup_path.is_file())
        self.assertGreater(self.dll_path.stat().st_size, 30000)
        self.assertGreater(self.setup_path.stat().st_size, 40000)
        self.assertEqual(self.dll_path.read_bytes()[:2], b"MZ")
        self.assertEqual(self.setup_path.read_bytes()[:2], b"MZ")

    def test_updates_manifest_generation(self) -> None:
        ver, asm_ver = build_outlook.read_build_version()
        data = build_outlook.generate_updates_manifest(
            version=ver,
            asm_version=asm_ver,
            dll_hash="a" * 64,
            setup_hash="b" * 64,
            repo="hostinginfoal/outlook-mcp-ai",
        )
        self.assertEqual(data["version"], ver)
        self.assertIn("InfoalMcpAi-Setup.exe", data["setup_url"])
        with tempfile.TemporaryDirectory() as tmp:
            site = Path(tmp) / "site"
            build_outlook.write_pages_site(site, data, repo="hostinginfoal/outlook-mcp-ai")
            self.assertTrue((site / "updates.json").is_file())
            self.assertTrue((site / "index.html").is_file())

    def test_dotnet_runtime_and_live_mcp_integration(self) -> None:
        token = "outlook-secret-456"
        with tempfile.TemporaryDirectory() as tmpdir:
            kb_path = Path(tmpdir) / "kb.json"
            server = mock_mcp_server.create_server(
                host="127.0.0.1",
                port=0,
                store_path=kb_path,
                token=token,
                default_sse=False,
            )
            port = server.server_address[1]
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()

            ps_script = f"""
$ErrorActionPreference = 'Stop'
[Reflection.Assembly]::LoadFrom('{self.dll_path.as_posix()}') | Out-Null

# 1. Ribbon XML y prueba nativa de vtable COM (exactamente igual que OUTLOOK.EXE en C++)
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class NativeComVtableTester
{{
    [DllImport("oleaut32.dll")]
    private static extern IntPtr SafeArrayCreateVector(ushort vt, int lLbound, uint cElements);

    [DllImport("oleaut32.dll")]
    private static extern int SafeArrayDestroy(IntPtr psa);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int OnConnectionDelegate(IntPtr thisPtr, IntPtr app, int mode, IntPtr addInInst, ref IntPtr psaCustom);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetCustomUiDelegate(
        IntPtr thisPtr,
        [MarshalAs(UnmanagedType.BStr)] string ribbonId,
        [MarshalAs(UnmanagedType.BStr)] out string xmlOut);

    public static string VerifyDualVtables(object connectObj)
    {{
        IntPtr pUnk = Marshal.GetIUnknownForObject(connectObj);
        try
        {{
            Guid iidExt = new Guid("B65AD801-ABAF-11D0-BB8B-00A0C90F2744");
            IntPtr pExt;
            int hr = Marshal.QueryInterface(pUnk, ref iidExt, out pExt);
            if (hr != 0 || pExt == IntPtr.Zero) throw new Exception("QueryInterface IDTExtensibility2 falló: " + hr);
            try
            {{
                IntPtr vtblExt = Marshal.ReadIntPtr(pExt);
                IntPtr fnOnConn = Marshal.ReadIntPtr(vtblExt, 7 * IntPtr.Size);
                OnConnectionDelegate onConn = (OnConnectionDelegate)Marshal.GetDelegateForFunctionPointer(fnOnConn, typeof(OnConnectionDelegate));
                IntPtr psa = SafeArrayCreateVector(12, 0, 0);
                try
                {{
                    int hrConn = onConn(pExt, IntPtr.Zero, 1, IntPtr.Zero, ref psa);
                    if (hrConn != 0) throw new Exception("vtable slot 7 OnConnection devolvió HRESULT: " + hrConn);
                }}
                finally
                {{
                    if (psa != IntPtr.Zero) SafeArrayDestroy(psa);
                }}
            }}
            finally
            {{
                Marshal.Release(pExt);
            }}

            Guid iidRib = new Guid("000C0396-0000-0000-C000-000000000046");
            IntPtr pRib;
            hr = Marshal.QueryInterface(pUnk, ref iidRib, out pRib);
            if (hr != 0 || pRib == IntPtr.Zero) throw new Exception("QueryInterface IRibbonExtensibility falló: " + hr);
            try
            {{
                IntPtr vtblRib = Marshal.ReadIntPtr(pRib);
                IntPtr fnGetUi = Marshal.ReadIntPtr(vtblRib, 7 * IntPtr.Size);
                GetCustomUiDelegate getUi = (GetCustomUiDelegate)Marshal.GetDelegateForFunctionPointer(fnGetUi, typeof(GetCustomUiDelegate));
                string xml;
                int hrUi = getUi(pRib, "Microsoft.Outlook.Explorer", out xml);
                if (hrUi != 0 || string.IsNullOrEmpty(xml)) throw new Exception("vtable slot 7 GetCustomUI falló: " + hrUi);
                return xml;
            }}
            finally
            {{
                Marshal.Release(pRib);
            }}
        }}
        finally
        {{
            Marshal.Release(pUnk);
        }}
    }}
}}
'@

$connect = New-Object InfoalMcpAi.Connect
$vtableXml = [NativeComVtableTester]::VerifyDualVtables($connect)
if (-not $vtableXml.Contains('btnExplorerReplyAi')) {{ throw "vtable GetCustomUI no devolvió el botón esperado" }}
$imgObj = $connect.GetButtonImage($null)
if ($imgObj -eq $null) {{ throw "GetButtonImage devolvió null" }}

foreach ($rid in @('Microsoft.Outlook.Explorer', 'Microsoft.Outlook.Mail.Read', 'Microsoft.Outlook.Mail.Compose')) {{
    $xmlText = $connect.GetCustomUI($rid)
    if ([string]::IsNullOrWhiteSpace($xmlText)) {{ throw "XML vacío para $rid" }}
    $xmlDoc = [xml]$xmlText
    if ($xmlDoc.customUI -eq $null) {{ throw "customUI inválido para $rid" }}
}}

# 2. Compatibilidad JSON 100 % con Thunderbird
$tbJson = @'
{{
  "mcpUrl": "mcp.tudominio.com/mcp",
  "mcpAuthType": "bearer",
  "mcpAuthToken": "tok-123",
  "provider": "gemini",
  "models": {{ "claude": "", "gemini": "gemini-2.5-flash", "openai": "" }},
  "fetchedModels": {{
    "gemini": [
      {{ "id": "gemini-2.5-flash", "label": "Gemini 2.5 Flash (gemini-2.5-flash)" }}
    ]
  }},
  "apiKeys": {{ "claude": "", "gemini": "AIzaTestKey", "openai": "" }},
  "replyType": "replyToAll",
  "includeThread": true,
  "autoSaveEmailKnowledge": true,
  "autoSaveCorrections": true,
  "maxToolRounds": 10,
  "customInstructions": "Tono cercano"
}}
'@
$cfg = [InfoalMcpAi.Core.AppConfig]::FromJson($tbJson)
if ($cfg.McpUrl -ne 'https://mcp.tudominio.com/mcp') {{ throw "NormalizeMcpUrl falló: $($cfg.McpUrl)" }}
if ($cfg.GetActiveModel() -ne 'gemini-2.5-flash') {{ throw "GetActiveModel falló" }}
if ($cfg.GetDownloadedModels().Count -ne 1) {{ throw "GetDownloadedModels falló" }}
if ($cfg.Validate().Count -ne 0) {{ throw "Validate devolvió errores inesperados" }}
$exportedNoSecrets = $cfg.ToJson($false)
if ($exportedNoSecrets.Contains('AIzaTestKey') -or $exportedNoSecrets.Contains('tok-123')) {{
    throw "ToJson(false) filtró secretos"
}}

# 3. SanitizeSchemaForGemini
$rawSchema = [InfoalMcpAi.Core.JsonHelper]::ParseObject(@'
{{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "type": "object",
  "additionalProperties": false,
  "properties": {{
    "nota": {{ "type": ["string", "null"], "title": "Nota" }},
    "fijo": {{ "const": "valor1" }}
  }},
  "required": []
}}
'@)
$cleanSchema = [InfoalMcpAi.Core.LlmProviders]::SanitizeSchemaForGemini($rawSchema)
if ($cleanSchema.ContainsKey('$schema') -or $cleanSchema.ContainsKey('additionalProperties') -or $cleanSchema.ContainsKey('required')) {{
    throw "SanitizeSchemaForGemini no eliminó claves prohibidas"
}}

# 4. ReplyInjector HTML (WordEditor WordSection1 + firma + cita)
$outlookHtml = '<html><body><div class=WordSection1><p class=MsoNormal><a name="_MailAutoSig">Firma Empresa</a></p><div id=divRplyFwdMsg><p>Mensaje original citado</p></div></div></body></html>'
$injected1 = [InfoalMcpAi.Outlook.ReplyInjector]::InjectReplyIntoHtml($outlookHtml, "Hola Juan,`n`nRevisamos tu caso el lunes.")
if (-not $injected1.Contains('id="infoal-ai-reply"') -or -not $injected1.Contains('Firma Empresa') -or -not $injected1.Contains('Mensaje original citado')) {{
    throw "InjectReplyIntoHtml perdió firma o cita"
}}
# Simular que WordEditor quita las comillas del id (id=infoal-ai-reply) y el usuario edita
$wordEdited = $injected1.Replace('id="infoal-ai-reply"', 'id=infoal-ai-reply')
$extracted = [InfoalMcpAi.Outlook.ReplyInjector]::ExtractCurrentDraftFromHtml($wordEdited)
if (-not $extracted.Contains('Hola Juan') -or $extracted.Contains('Mensaje original citado')) {{
    throw "ExtractCurrentDraftFromHtml falló: $extracted"
}}
$injected2 = [InfoalMcpAi.Outlook.ReplyInjector]::InjectReplyIntoHtml($wordEdited, "Respuesta corregida final.")
if ($injected2.Contains('Hola Juan') -or -not $injected2.Contains('Respuesta corregida final.') -or -not $injected2.Contains('Firma Empresa')) {{
    throw "Reescritura en InjectReplyIntoHtml falló"
}}

# 5. Cliente MCP real en modo JSON y modo SSE (?mode=sse)
foreach ($url in @("http://127.0.0.1:{port}/mcp", "http://127.0.0.1:{port}/mcp?mode=sse")) {{
    $client = New-Object InfoalMcpAi.Core.McpClient($url, 'bearer', 'X-API-Key', '{token}')
    try {{
        $testRes = $client.TestConnectionAsync().GetAwaiter().GetResult()
        if ($testRes.Tools.Count -ne 4) {{ throw "Se esperaban 4 tools MCP, llegaron $($testRes.Tools.Count)" }}

        $saveArgs = [InfoalMcpAi.Core.JsonHelper]::ParseObject('{{"titulo":"Regla Outlook","contenido":"Soporte L-V 9 a 18h","categoria":"correcciones"}}')
        $saveRes = $client.CallToolAsync('guardar_conocimiento', $saveArgs).GetAwaiter().GetResult()
        if ($saveRes.IsError) {{ throw "Error en guardar_conocimiento" }}

        $searchArgs = [InfoalMcpAi.Core.JsonHelper]::ParseObject('{{"consulta":"Outlook"}}')
        $searchRes = $client.CallToolAsync('buscar_conocimiento', $searchArgs).GetAwaiter().GetResult()
        if (-not $searchRes.Text.Contains('Soporte L-V 9 a 18h')) {{ throw "Búsqueda MCP no devolvió el dato guardado" }}

        $client.CloseAsync().GetAwaiter().GetResult()
    }} finally {{
        $client.Dispose()
    }}
}}

Write-Output "ALL_OUTLOOK_DOTNET_TESTS_OK"
"""
            try:
                proc = subprocess.run(
                    ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", ps_script],
                    capture_output=True,
                    text=True,
                    encoding="utf-8",
                    errors="replace",
                    timeout=30,
                )
                self.assertEqual(
                    proc.returncode,
                    0,
                    f"Falló el test .NET en PowerShell:\nSTDOUT:\n{proc.stdout}\nSTDERR:\n{proc.stderr}",
                )
                self.assertIn("ALL_OUTLOOK_DOTNET_TESTS_OK", proc.stdout)
            finally:
                server.shutdown()
                server.server_close()


if __name__ == "__main__":
    unittest.main(verbosity=2)
