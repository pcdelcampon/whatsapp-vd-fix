<p align="center">
  <img src="assets/desc_03.jpeg" alt="WhatsAppVDFix — Parche sin destellos en Windows 11 para las capas invisibles de WhatsApp Desktop (WebView2) en escritorios virtuales" width="100%" />
</p>

<h1 align="center">WhatsAppVDFix</h1>

<p align="center">
  <img src="https://img.shields.io/badge/OS-Windows%2011-0078D6?style=flat-square&logo=windows11&logoColor=white" alt="Windows 11" />
  <img src="https://img.shields.io/badge/C%23-Win32%20%2F%20DWM-512BD4?style=flat-square" alt="C# Win32 DWM" />
  <img src="https://img.shields.io/badge/CPU%20en%20reposo-0%25-25D366?style=flat-square" alt="0% CPU en reposo" />
  <img src="https://img.shields.io/badge/Binario-~9.5%20KB-1E293B?style=flat-square" alt="~9.5 KB" />
  <img src="https://img.shields.io/badge/Licencia-MIT-green?style=flat-square" alt="Licencia MIT" />
</p>

<p align="center">
  <a href="README.md">English</a> · <strong>Español</strong>
</p>

Un parche diminuto, sin dependencias y dirigido por eventos para Windows 11 (~220 líneas de C#, compila a ~9.5 KB) que corrige el **bug de capa invisible que bloquea los clics** provocado por **WhatsApp Desktop (Microsoft Store / WebView2)** al cambiar entre **escritorios virtuales de Windows 11**.

---

## ¿Qué es?

**WhatsAppVDFix** es un parche minimalista en segundo plano para Windows 11 — no es una aplicación pesada ni agrega íconos innecesarios en la bandeja del sistema. Corre con **0 % de CPU en reposo**, **no requiere permisos de Administrador**, **no hace conexiones de red** y su único propósito es corregir un bug puntual de Win32/DWM en WhatsApp WebView2 hasta que Meta/Microsoft lo corrija oficialmente.

<p align="center">
  <img src="assets/desc_01.jpeg" alt="Comparativa Antes y Después del bug de la capa invisible msedgewebview2.exe y la corrección con WhatsAppVDFix" width="100%" />
  <br />
  <sub><em>Ejemplo mostrado con WhatsApp acoplado a la mitad izquierda; el bug (y el parche) aplica a cualquier tamaño, posición o monitor que ocupe WhatsApp.</em></sub>
</p>

### Características clave
- **Funciona en cualquier configuración de pantallas**: completamente independiente del número de monitores (uno o varios, misma o distinta escala DPI) y de dónde o qué tamaño tenga WhatsApp (flotante, acoplado o maximizado).
- **Solución de raíz (sin minimizar)**: nunca minimiza, mueve, redimensiona, activa ni altera el orden de capas (Z-order) de la ventana de WhatsApp.
- **Cero destellos**: sin parpadeos al volver a un escritorio donde otra ventana está encima de WhatsApp.
- **Preserva posición y foco**: mantiene intactos el Snap, las coordenadas exactas, el Z-order y el cursor en la ventana donde estabas escribiendo.
- **Compilado localmente y 100 % auditable**: se compila en tu propio equipo a partir de un único archivo `WhatsAppVDFix.cs` usando el compilador `csc.exe` integrado en Windows — sin dependencias ni alertas de Windows SmartScreen.

---

## ¿Por qué existe este parche? (Causa raíz técnica)

### El síntoma
En cualquier PC con **Windows 11** (con uno o varios monitores), si dejas abierta la app **WhatsApp Desktop** de Microsoft Store en un escritorio virtual y cambias a otro escritorio (`Win + Ctrl + ← / →`):
- El área exacta que ocupa WhatsApp en su escritorio original queda **completamente muerta a los clics** en los demás escritorios virtuales (no responden clics izquierdos, derechos ni íconos del escritorio como la Papelera).
- Todo lo que quede fuera del rectángulo de WhatsApp sigue funcionando normalmente.

### Causa raíz (verificada vía Win32 / DWM)

<p align="center">
  <img src="assets/desc_02.jpeg" alt="Diagrama 3D de capas DWM mostrando WhatsApp.Root, msedgewebview2.exe y Program Manager" width="100%" />
</p>

Al cambiar de escritorio virtual, Windows oculta la ventana anfitriona `WhatsApp.Root` (`DWMWA_CLOAKED = 2`), pero su ventana compañera **`msedgewebview2.exe`** (`Chrome_WidgetWin_1`, estilo `WS_EX_LAYERED | WS_EX_TOOLWINDOW`) permanece sin ocultar (`DWMWA_CLOAKED = 0`) y sin `WS_EX_TRANSPARENT` justo encima de `Program Manager`, absorbiendo todos los clics.

**WhatsAppVDFix** escucha los eventos nativos de DWM (`EVENT_OBJECT_CLOAKED`, `EVENT_OBJECT_UNCLOAKED`, `EVENT_OBJECT_SHOW`, `EVENT_SYSTEM_FOREGROUND`):
- Cuando `WhatsApp.Root` queda oculto en otro escritorio virtual → activa **`WS_EX_TRANSPARENT` (`0x20`)** en `msedgewebview2.exe` para que todos los clics pasen limpiamente al escritorio.
- Cuando vuelves al escritorio de WhatsApp → quita **`WS_EX_TRANSPARENT`** al instante para que WhatsApp vuelva a recibir clics normalmente.
- Nunca afecta pestañas normales de Microsoft Edge ni WhatsApp Web en el navegador.

---

## Cómo instalar

### Opción 1 — Instalación rápida en 1 línea *(Recomendada)*
Abre **PowerShell** (usuario normal, **no requiere Administrador**) y ejecuta:

```powershell
irm https://raw.githubusercontent.com/pcdelcampon/whatsapp-vd-fix/main/install.ps1 | iex
```

### Opción 2 — Descarga e inspección manual
1. Descarga el ZIP del repositorio (**Code → Download ZIP**) y descomprímelo.
2. Revisa `WhatsAppVDFix.cs` e `install.ps1` si lo deseas.
3. Abre **PowerShell** en la carpeta descomprimida y ejecuta:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

---

## Cómo verificar o desactivar temporalmente

- Verificar que está activo: `Get-Process WhatsAppVDFix`
- Desactivar el inicio automático temporalmente: **Configuración → Aplicaciones → Inicio → WhatsAppVDFix (Desactivado)** y `Stop-Process -Name WhatsAppVDFix`.

---

## Cómo desinstalar

Cuando Meta corrija el bug oficialmente (o cuando quieras quitarlo), ejecuta en PowerShell:

```powershell
irm https://raw.githubusercontent.com/pcdelcampon/whatsapp-vd-fix/main/uninstall.ps1 | iex
```

O usando el script guardado localmente:

```powershell
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\WhatsAppVDFix\uninstall.ps1"
```

Esto detiene el proceso, restaura `WS_EX_TRANSPARENT` en cualquier ventana activa de WhatsApp, elimina la entrada de inicio automático del registro y borra `%LOCALAPPDATA%\Programs\WhatsAppVDFix`.

---

## Licencia

Distribuido bajo la [Licencia MIT](LICENSE).
