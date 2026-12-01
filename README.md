# Infoal MCP AI — Complemento para Microsoft Outlook de escritorio

Complemento para **Microsoft Outlook Clásico en Windows** (Office 2016, 2019, 2021, 2024 y Microsoft 365 de escritorio) compatible con **cuentas IMAP, POP3 y Exchange**, conectado directamente a cualquier **servidor MCP remoto** (Streamable HTTP) y a **Claude (Anthropic)**, **Gemini (Google)** u **OpenAI (GPT)**.

## Funcionalidades principales

- **Instalación en 1 clic sin permisos de administrador (`InfoalMcpAi-Setup.exe`)**:
  - Se instala en el perfil del usuario tanto para Outlook de 64 bits como de 32 bits, sin requerir permisos de administrador ni componentes adicionales.
  - Incluye comprobación y descarga automática de nuevas versiones en segundo plano.
- **Configuración sencilla e intercambiable con Thunderbird**:
  - Introduce la URL de tu servidor MCP (por ejemplo `https://mcp.tudominio.com/mcp`), elige el tipo de autenticación si la requiere (`Sin autenticación`, `Bearer Token` o `Cabecera HTTP personalizada`) y prueba la conexión viendo en directo las herramientas disponibles.
  - Elige proveedor (**Claude**, **Gemini** u **OpenAI**), carga en vivo los modelos habilitados en tu API Key y selecciona tu modelo por defecto. Las claves se guardan únicamente en local en tu equipo.
  - Permite exportar e importar la configuración en JSON (100 % compatible con el complemento de Thunderbird).
- **Responder con IA (MCP)**:
  - Disponible en la ventana principal de Outlook (**Inicio → grupo Infoal MCP**) y al abrir cualquier correo.
  - Analiza el correo y su conversación, consulta las herramientas de tu MCP antes de redactar, permite cambiar de modelo al instante y abre la ventana de respuesta de Outlook con el borrador listo para revisar (respetando tu firma e historial citado, sin enviarlo automáticamente).
- **Corregir / Reescribir con IA y aprendizaje continuo**:
  - Disponible en la ventana de redacción de mensajes y en respuestas en línea.
  - Permite indicar cualquier ajuste (o usar sugerencias rápidas como *Más breve*, *Más formal*, *Más cercano* o *Próximos pasos*), registra automáticamente la corrección en el MCP y actualiza el borrador al instante.

---

## Instalación en Microsoft Outlook

- **Página de descarga**: https://hostinginfoal.github.io/outlook-mcp-ai/
- **Instalador directo (`.exe`)**: https://github.com/hostinginfoal/outlook-mcp-ai/releases/latest/download/InfoalMcpAi-Setup.exe

1. Descarga y ejecuta `InfoalMcpAi-Setup.exe` *(si Windows SmartScreen muestra un aviso azul de editor desconocido, pulsa **Más información → Ejecutar de todas formas**)* y pulsa **Instalar / Actualizar en Outlook**.
2. En la ventana de **Configuración** que se abrirá al finalizar, introduce la URL de tu MCP, pega la API Key de tu proveedor de IA, pulsa **Cargar modelos de la API**, elige el modelo por defecto y guarda.
3. Abre (o reinicia si ya estaba abierto) **Microsoft Outlook** (versión clásica de escritorio): verás el grupo **Infoal MCP** en la cinta de opciones.

> **Nota:** Este complemento es para **Outlook Clásico de escritorio en Windows** (el único Outlook que permite complementos sobre buzones IMAP/POP3). Para desinstalarlo en cualquier momento, abre `InfoalMcpAi-Setup.exe` y pulsa **Desinstalar**, o desinstálalo desde *Configuración de Windows → Aplicaciones instaladas*.
