# Resolume Dashboard

Arrange composition, group, layer and clip dashboards on a freely zoomable canvas. Link matching dials across panels and drive them with MIDI. Build your own panels from any effect parameter, and watch layers in a preview matrix. The controller follows the active composition through Arena’s local web server.

[Download for Windows x64](https://github.com/Elbartovj/resolume-dashboard/releases/latest/download/Dashboard-x64.zip) · [Guide en français](LIRE-MOI.txt)

![Example workspace with five panels and linked controls](preview.png)

## Quick start

1. Enable the web server in Resolume Arena preferences. Start Dashboard.exe on the same PC. The controller detects the port, with 8080 as its fallback.
2. Click a source or drag a selection from the list. Selecting a clip here opens its controls without triggering playback.
3. Drag panel headers to move, resize from any edge, or double-click the title to rename a panel. Use Ctrl + wheel to zoom, and middle drag to pan.
4. Click + Perso, then Pipette, to collect up to eight clips or parameters in a custom panel. Right-click a control to rename or remove it. Names stay in Dashboard and never change Arena.
5. Open Previews to place live layer outputs in a matrix. This installs the bundled Dash Preview plugin in the Extra Effects folder of Arena. Pictures travel through textures shared on the graphics card, with local memory as a fallback. Advanced Output screens set to Spout also appear in the source list.
6. Save layouts with Ctrl + S. Recall just the layout or explicitly restore values to the live composition.

| Shortcut | Action |
| --- | --- |
| G / Ctrl + G | Group the selection automatically / choose a group name |
| Ctrl + L | MIDI Learn for absolute CC, note toggles and pitch bend |
| Ctrl + P | Pick a parameter for a custom panel |
| Ctrl + Shift + M | Open the preview matrix |
| F1 | Searchable tutorial (French) |
| Ctrl + M | Toggle magnetic alignment |
| Ctrl + Shift + wheel | Resize the selected panels |
| Ctrl + 1 | Fit all panels |

Group links follow the original Link number even after rearranging dials. MIDI targets open panels. Presets and mappings stay in %LOCALAPPDATA%\ArenaDashboard. Tested with Arena 7.29 and simulated MIDI input. The executable is unsigned.

## Français

Pilote la composition active sans importer de fichier. Déplace, redimensionne et regroupe les panneaux, puis associe les Links à ton contrôleur MIDI. Crée tes panneaux perso avec la pipette et renomme chaque commande par clic droit. Consulte le [guide complet](LIRE-MOI.txt) pour les raccourcis et les presets.

## Build and test

Use Windows x64 with .NET Framework 4.8 and Visual Studio with the .NET desktop development tools. Run **build.cmd** to create Fluide\Dashboard.exe. For a local test without Arena, run **mock.cmd** followed by **node mock.cjs** with Node.js installed. **CheckRename.cmd** and **node checkRename.cjs** test the renaming of controls. **CheckSpout.cmd** tests Spout reception and needs one running sender.

The Dash Preview plugin builds with CMake. Provide the Resolume FFGL SDK and GLEW in third_party\ffgl and third_party\glew, or pass -DTP=path.

## License

Free and open source software under the [GNU General Public License](LICENSE), version 3 or later (GPL-3.0-or-later). You can use, study, share and change it. Versions you distribute must stay under the same license, with their source code. There is no warranty. The Dash Preview plugin includes the Resolume FFGL SDK and GLEW: see [THIRD-PARTY.txt](THIRD-PARTY.txt).

Independent project for Resolume Arena.
