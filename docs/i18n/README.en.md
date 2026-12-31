# PickSnap

**Keep screenshots on a clothesline at the top of your Windows desktop, and save copied text in an envelope**

[Download](https://github.com/lurrrrrr/PickSnap/releases/latest) · [简体中文](../../README.md)

## See it in action

### Free placement and horizontal scrolling

Drag clips freely along the rope to arrange spacing (saved automatically), and scroll the mouse wheel to browse smoothly when screenshots exceed one screen. Click an image to copy, double-click to open, or drag it straight into other apps.

<img src="../assets/rope-interact.gif" width="760" alt="Free clip placement and horizontal scrolling">

### Desktop pinning and the image basket

Click any clip to pin the image on top of your desktop (drag to move, wheel to zoom, `Ctrl+wheel` for opacity, right-click for Copy / Extract text / Edit / Return), then click its thumbtack to fly it back. Use the basket to preview, take hanging items off the rope, or hang pending items back together.

<img src="../assets/pin-and-basket.gif" width="760" alt="Desktop pinning with opacity control and image basket">

### Text recognition and text envelope

Extract text directly from any image via right-click menus, the editor toolbar, or region capture (powered locally by Windows). Save notes to the text envelope to pin favorites, create/edit notes with auto-save, search, and undo deletions.

<img src="../assets/text-and-ocr.gif" width="760" alt="Text recognition and editable text envelope with pinned notes">

## Get started

1. Download and fully extract `PickSnap-2.1.6-windows-x64.zip` from Releases.
2. Run `Install.cmd` to install under `%LOCALAPPDATA%\Programs\PickSnap` and create a desktop shortcut (no administrator access required).
3. Take a screenshot, move the pointer to the top edge, and click an image to copy it.

Requires Windows 10/11 x64 and .NET Framework 4.8. The built-in image editor needs Microsoft Edge WebView2 Runtime (region-capture annotation does not).

| Feature | Usage |
| --- | --- |
| Show / hide rope | `Ctrl+Alt+T`, tray icon, or move pointer to the top edge |
| Region capture | `Ctrl+Alt+S`; `Enter` finishes, `Esc` cancels; includes one-click text recognition and Pin |
| Edit an image | Hold an image or choose Edit; supports crop, rotate, flip, color/filters, annotations, mosaic/blur redaction, area erase, 1:1 view, and `Ctrl+C`/`Ctrl+V`/`Delete` |
| Extract text | Right-click an image, capture toolbar, or editor toolbar to extract text and copy or save to the envelope |
| Collection | Separate image and text switches in the tray and settings |
| Appearance | Five rope themes; light, dark, or system colors; multi-display support |

## Data, updates & removal

- **Retention**: Seven-day cleanup is enabled by default for collected image copies (sent to the Recycle Bin; disable it or save a copy for long-term storage). The text envelope keeps up to 100 entries (up to 50 pinned).
- **Privacy**: All images, notes, and settings stay local in `data/`. Update checks only query GitHub Releases.
- **Updates & uninstall**: Open **Settings → Updates and uninstall** to check for updates or uninstall (data is kept by default unless you choose to delete it).

## Credits

Based on [Tendedero](https://github.com/alejandrobujan/tendedero) and [PicRope](https://github.com/Renly1994/PicRope). Thanks to Alejandro Buján, Renly1994 and upstream contributors. See [LICENSE](../../LICENSE) and [NOTICE](../../NOTICE).
