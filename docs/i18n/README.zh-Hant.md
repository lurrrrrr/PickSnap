# PickSnap

**把截圖掛在螢幕頂邊，把零散文字收進信封。** 輕量的 Windows 剪貼展示工具，方便複製、拖放和對照。

[下載最新版](https://github.com/lurrrrrr/PickSnap/releases/latest) · [简体中文](../../README.md)

## 看看實際操作

### 自由擺放與橫向瀏覽

按住小夾子沿繩子拖動自由留出間距，位置自動記住；圖片超出一屏時滾動滑鼠滾輪即可絲滑橫向瀏覽。單擊圖片複製、雙擊開啟原圖，按住圖片可直接拖到其他程式。

<img src="../assets/rope-interact.gif" width="760" alt="自由拖夾子擺放與橫向滾輪瀏覽">

### 桌面貼圖與圖片籃子

單擊小夾子變成置頂貼圖，支援拖曳、滾輪縮放、`Ctrl+滾輪` 調透明度及右鍵快捷選單（複製、識別文字、編輯、掛回）；單擊頂部圖釘輕盈掛回。圖片籃子清楚區分「已掛上／待掛」，支援多選取下與批次掛回。

<img src="../assets/pin-and-basket.gif" width="760" alt="桌面貼圖、透明度調節與圖片籃子">

### 離線識別文字（OCR）與文字信封

右鍵圖片、區域截圖工具列或圖片編輯器頂欄點擊「識別文字」，呼叫 Windows 內建離線引擎擷取文字並可一鍵複製或存入文字信封。信封支援新建便籤、圖釘置頂常駐、線上編輯自動保存、搜尋與復原刪除。

<img src="../assets/text-and-ocr.gif" width="760" alt="離線識別文字與文字信封">

演示使用範例內容與實際介面，字幕為簡體中文。

## 快速開始

1. 下載並完整解壓縮 `PickSnap-2.1.6-windows-x64.zip`。
2. 執行 `Install.cmd`，安裝到 `%LOCALAPPDATA%\Programs\PickSnap`（不需管理員權限）。
3. 截圖後將滑鼠移到螢幕頂邊展開繩子，單擊圖片即可複製。

需要 Windows 10/11 x64 與 .NET Framework 4.8；圖片編輯器需要 Microsoft Edge WebView2 Runtime（區域截圖標註不依賴它）。

- 顯示／收起：預設 `Ctrl+Alt+T`；區域截圖：`Ctrl+Alt+S`（皆可自訂）。
- 區域截圖：`Enter` 完成、`Esc` 取消，支援標註與一鍵「識別文字」「貼圖」。
- 圖片編輯：長按圖片或右鍵「編輯」，支援裁切、旋轉、翻轉、調色、濾鏡、標註、馬賽克／模糊打碼、框選清除與 1:1 檢視。
- 離線 OCR 與文字信封：呼叫 Windows 內建離線 OCR 擷取文字；信封支援新建、置頂、編輯、搜尋與復原刪除。
- 外觀與多螢幕：五套繩子主題，支援淺色、深色與跟隨系統。

## 保留、更新與解除安裝

- 預設開啟七天舊圖清理，過期收集副本移入資源回收筒（長期保存請關閉清理或另存副本）；文字最多保留 100 條（最多置頂 50 條）。
- 所有資料皆保存在本機 `data/` 目錄中，不上傳收集內容（僅檢查更新時連線 GitHub Releases）。
- 在「設定 → 更新與卸載」中可檢查更新或解除安裝（預設保留資料以便重裝恢復）。



基於 [Tendedero](https://github.com/alejandrobujan/tendedero) 與 [PicRope](https://github.com/Renly1994/PicRope) 開發，感謝原作者與貢獻者。[LICENSE](../../LICENSE) · [NOTICE](../../NOTICE)。
