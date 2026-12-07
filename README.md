# CiA EDS Editor

獨立的 **.NET 9 Windows Forms** CiA 301 / CiA 306 CANopen **EDS (Electronic Data Sheet)** 與 **DCF (Device Configuration File)** 編輯及合規驗證工具。核心解析與驗證引擎由零自研（無 GPLv3 相依），搭配現代深色扁平側邊摺疊導覽介面（Modern Dark Flat Side-Menu UI）。

---

## 主要功能特色

- **Modern Dark Flat 側邊摺疊導覽介面**
  - 左側採手風琴式下拉子選單設計，並支援 `240px ↔ 56px` 側邊欄收合與左側作用指示條。
  - 右側單一主內容容器切換五大視圖，保留編輯狀態不閃爍。
- **高保真 CiA 306 EDS / DCF 解析與序列化**
  - 嚴格採用十六進位 `SubIndex` 解析（如 `subA` = `0x0A`、`sub10` = `0x10`），避免十進位碰撞。
  - 支援 `$NODEID+offset` 表達式、`CompactSubObj` 展開、`[DeviceComissioning]` / `[DeviceCommissioning]` 雙拼法容錯。
  - 完整保留 `;` 註解行（如 `;StorageLocation=RAM`）、未知區段、額外鍵值與不合規 `AccessType` 原文。
  - 採暫存檔 Flush 後原子覆蓋存檔（`SaveToFileAtomic`），避免寫入異常損毀既有檔案。
- **Device & File Info 編輯器**
  - 雙欄卡片式管理 `[FileInfo]`、`[DeviceInfo]`（含 8 組鮑率核取方塊）、`[DeviceComissioning]`、`[DummyUsage]` 與 `[Comments]`。
- **Object Dictionary 三欄編輯器**
  - 左側依 CiA 301 位址分區（`1000–1FFF`、`2000–5FFF`、`6000–9FFF` 等）之分類樹、中央可搜尋與區域篩選表格、右側完整屬性檢視編輯器。
  - 支援新增自訂物件或從 CiA 301 標準通訊物件目錄快速插入，並自動推算下一個可用十六進位 `SubIndex`。
- **視覺化 PDO Mapping 編輯器**
  - 支援 RPDO (`0x1400/0x1600`) 與 TPDO (`0x1800/0x1A00`) 通道新增、刪除、Communication 參數與 `$NODEID+` COB-ID 控制旗標編輯。
  - 內建自繪 **64-bit Payload 視覺化配置進度條**，並依 CiA 301 Corrigendum 3 自動篩選符合方向與 `PDOMapping=1` 的候選物件（支援 `rwr`/`rww` 與 RPDO Dummy 填補）。
- **即時 CiA 301 / 306 合規驗證器（18 條規則）**
  - 變更內容或調整試算 `Node-ID` 時即時重算，雙擊診斷列項目即可自動跳轉至對應 Object Dictionary 或 PDO 通道。
- **Raw EDS / DCF Preview**
  - 即時切換 EDS / DCF 序列化純文字預覽並支援一鍵複製。

---

## 專案目錄架構

```text
EdsEditor/
├── CiA.EdsEditor.sln
├── .gitignore
├── .gitattributes
├── README.md
├── src/
│   ├── CiA.EdsEditor.Core/              # .NET 9 純淨核心引擎（無 UI 相依）
│   │   ├── Models/                      # CiA 301 型別、EDS 區段、OD 物件、PDO 與驗證結果模型
│   │   ├── Parsing/                     # ValueExpressionParser、EdsParser、EdsSerializer
│   │   └── Services/                    # EdsTemplateFactory、PdoMappingService、CiAValidator
│   └── CiA.EdsEditor.WinForms/          # .NET 9 Windows Forms x64 圖形介面
│       ├── Controls/                    # 五大核心工作視圖與 64-bit PDO 配置條控制項
│       ├── Dialogs/                     # 新增物件與新增 SubIndex 對話框
│       └── Theme/                       # UiPalette 深色色票與共用 GDI 資源快取
└── tests/
    └── CiA.EdsEditor.Core.Tests/        # xUnit 單元測試套件
```

---

## 環境需求與建置指令

- **SDK**：[.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)（Windows x64 桌面執行環境）

```powershell
# 建置整個解決方案（Release）
dotnet build CiA.EdsEditor.sln -c Release

# 執行全部 xUnit 單元測試
dotnet test CiA.EdsEditor.sln -c Release --verbosity normal

# 啟動 WinForms 應用程式
dotnet run --project src/CiA.EdsEditor.WinForms/CiA.EdsEditor.WinForms.csproj -c Release
```

---

## 操作快捷鍵與檔案開啟

| 操作 / 快捷鍵 | 功能說明 |
| --- | --- |
| `Ctrl + N` | 建立標準 CiA 301 EDS 範本 |
| `Ctrl + O` | 開啟 `.eds` / `.dcf` 檔案 |
| `Ctrl + S` | 儲存目前檔案（原子寫入） |
| `F5` | 執行 CiA 301 / 306 合規檢查並開啟報告 |
| **拖放檔案** | 直接將 `.eds` 或 `.dcf` 檔案拖放至主視窗即可開啟 |

---

## 內建 CiA 301 / 306 驗證規則一覽

| 規則代碼 | 嚴重度 | 檢查內容 |
| --- | --- | --- |
| `CIA301-001` | Error | 缺少強制必備物件 `0x1000`、`0x1001` 或 `0x1018` |
| `CIA301-002` | Error | `0x1018` Identity Object 缺少 `sub0` 或 `sub1` (Vendor ID) |
| `CIA301-003` | Error | 無效的 `ObjectType` 代碼 |
| `CIA301-004` | Error | `VAR` 或子索引缺少／無效的 `DataType` |
| `CIA301-005` | Error | 無效的 `AccessType`（僅允許 `ro`、`wo`、`rw`、`const`、`rwr`、`rww`） |
| `CIA301-006` | Error | `ARRAY` / `RECORD` 缺少 `sub0`，或 `sub0` 型別非 `UNSIGNED8 (0x0005)` |
| `CIA301-007` | Warning | `SubNumber` 與實際子索引數不符，或 `sub0` 值與最大 `SubIndex` 不一致 |
| `CIA301-008` | Error | `DefaultValue` / `ParameterValue` 無法解析或超出 `DataType` 合法值域 |
| `CIA301-009` | Error | `LowLimit > HighLimit`，或 `DefaultValue` / `ParameterValue` 超出上下限 |
| `CIA301-010` | Error | 單一 PDO 通道映射總位元數超過 64 bits |
| `CIA301-011` | Error | PDO 映射目標不存在，或使用了未於 `[DummyUsage]` 啟用的 Dummy 型別 |
| `CIA301-012` | Error | PDO 映射目標未設定 `PDOMapping=1` |
| `CIA301-013` | Error | 違反 Corrigendum 3 PDO 方向限制（TPDO 限 `ro/const/rw/rwr`；RPDO 限 `wo/rw/rww` 與 Dummy） |
| `CIA301-014` | Warning | PDO 映射位元長度與目標物件 `DataType` 寬度不一致 |
| `CIA301-015` | Warning | PDO Communication 與 Mapping 物件未成對配置 |
| `CIA301-016` | Warning | 啟用中 PDO 的有效 COB-ID 重複衝突，或 11-bit 標準幀超過 `0x7FF` |
| `CIA306-001` | Warning | `[FileInfo]` 缺 `EDSVersion`、`[DeviceInfo]` 缺廠商／產品名稱，或 PDO 數量宣告不符 |
| `CIA306-002` | Info | 原始區段索引清單與實際物件存在差異（存檔時自動正規化） |
