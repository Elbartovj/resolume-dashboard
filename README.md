# Resolume Dashboard

Arrange composition, group, layer and clip dashboards on a freely zoomable canvas. Link matching dials across panels and drive them with MIDI. The controller follows the active composition through Arena’s local web server.

[Download for Windows x64](https://github.com/Elbartovj/resolume-dashboard/releases/latest/download/Dashboard-x64.zip) · [Guide en français](LIRE-MOI.txt)

![Example workspace with five panels and linked controls](preview.png)

## Quick start

1. Enable the web server in Resolume Arena preferences. Start Dashboard.exe on the same PC. The controller detects the port, with 8080 as its fallback.
2. Click a source or drag a selection from the list. Selecting a clip here opens its controls without triggering playback.
3. Drag panel headers to move, resize from any edge, or double-click the title to enter exact dimensions. Use Ctrl + wheel to zoom, and middle drag to pan.
4. Save layouts with Ctrl + S. Recall just the layout or explicitly restore values to the live composition.

| Shortcut | Action |
| --- | --- |
| G / Ctrl + G | Group the selection automatically / choose a group name |
| Ctrl + L | MIDI Learn for absolute CC, note toggles and pitch bend |
| Ctrl + M | Toggle magnetic alignment |
| Ctrl + Shift + wheel | Resize the selected panels |
| Ctrl + 1 | Fit all panels |

Group links follow the original Link number even after rearranging dials. MIDI targets open panels. Presets and mappings stay in %LOCALAPPDATA%\ArenaDashboard. Tested with Arena 7.29 and simulated MIDI input. The executable is unsigned.

## Français

Pilote la composition active sans importer de fichier. Déplace, redimensionne et regroupe les panneaux, puis associe les Links à ton contrôleur MIDI. Consulte le [guide complet](LIRE-MOI.txt) pour les raccourcis et les presets.

## Build and test

Use Windows x64 with .NET Framework 4.8 and Visual Studio with the .NET desktop development tools. Run **build.cmd** to create Fluide\Dashboard.exe. For a local test without Arena, run **mock.cmd** followed by **node mock.cjs** with Node.js installed.

Independent project for Resolume Arena.
