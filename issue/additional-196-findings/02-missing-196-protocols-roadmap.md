# Temuan Tambahan di Client `1.96.474931` — Audit 44 Protokol yang Belum Terdaftar

Untuk mencegah terulangnya error `ErrorCode: 500` ("Protocol doesn't have corresponding type registered") seperti pada Issue #3 (`46005`), dilakukan perbandingan otomatis antara enum `MX.NetworkProtocol.Protocol` di `global-metadata.dat` client `1.96.474931` dengan `Schale/MX/NetworkProtocol/ProtocolData.cs`.

Ditemukan **44 protokol** yang ada di client `1.96.474931` tetapi belum terdaftar di `Schale`. Berikut pengelompokannya berdasarkan risiko memicu crash saat pemain berinteraksi dengan UI.

---

## 1. Risiko Tinggi (UI Utama / Dipicu Otomatis oleh Pemain)

| Grup | Protokol yang Hilang | Posisi Enum di Client `1.96` | Dampak Jika Dipanggil |
| --- | --- | --- | --- |
| **Profile / StudentFrame** *(Issue #3)* | `Attachment_StudentFrameList`, `Attachment_StudentFrameAcquire`, `Attachment_StudentFrameAttach` | Setelah `Attachment_EmblemAttach = 46003` (`46004–46006`) | **Sudah terbukti crash (Issue #3)** saat buka Account Info / Profile. |
| **Student Mindscape Bloom** *(Issue #1 Re-Audit)* | `Character_AllocateEngraveNode` | Setelah `Character_PotentialGrowth = 2011` (`2012`) | Crash saat klik upgrade Mindscape Bloom di layar Student. |
| **Formasi / Echelon** | `Echelon_BatchSave` | Setelah `Echelon_PresetGroupRename = 5004` | Crash jika pemain menyimpan perubahan banyak formasi sekaligus. |
| **Misi / UI Tracking** | `Mission_NotifyUIEntered` | Setelah `Mission_GuideMissionSeasonList = 8006` | Rawan terpanggil otomatis saat pemain membuka tab UI tertentu untuk misi pemula/guide. |
| **Gacha Wish List** | `Shop_GachaWishListGet`, `Shop_GachaWishListSet`, `Shop_GachaWishListBuy` | Setelah `Shop_PickupSelectionGachaBuy = 10016` | Crash jika pemain membuka banner gacha yang memiliki fitur Wish List. |
| **Banner Telemetry** | `ContentLog_BannerClickLog` | Setelah `ContentLog_UIOpenStatistics = 32000` | Rawan terpanggil otomatis saat klik banner di lobby/shop. |
| **SNS** | `SNS_PostRead` | Setelah `PermanentRaid_GiveUp = 54003` | Crash jika fitur SNS post dibuka/dibaca. |

---

## 2. Risiko Menengah (Fitur Raid, Daily Record, Club, & Campaign Baru)

- **Raid & Grand Assault Reset**:
  - `Raid_Reset` (setelah `Raid_RankingIndex = 17021`)
  - `EliminateRaid_Reset` (setelah `EliminateRaid_RankingIndex = 45012`)
- **Daily Record / Streak Attendance**:
  - `DailyRecord_ClaimStreakReward`, `DailyRecord_SupplementSeasonAttendance`, `DailyRecord_ClaimSeasonReward`, `DailyRecord_RestoreStreakAttendance` (setelah `DailyRecord_Reward = 52000`)
- **Clan / Club Kick History**:
  - `Clan_KickHistoryCancel`, `Clan_KickHistoryList` (setelah `Clan_AllAssistList = 28020`)
- **Welcome Campaign** (7 protokol):
  - `WelcomeCampaign_GetInfo`, `WelcomeCampaign_ReceiveEnterReward`, `WelcomeCampaign_AttendanceReward`, `WelcomeCampaign_MissionList`, `WelcomeCampaign_MissionReward`, `WelcomeCampaign_MissionMultipleReward`, `WelcomeCampaign_Check`
- **Character Adaptation** (4 protokol):
  - `CharacterAdaptation_Sync`, `CharacterAdaptation_Start`, `CharacterAdaptation_GrowthStep`, `CharacterAdaptation_Receive`

---

## 3. Risiko Rendah (Event / Mode Khusus)

- **Event Clue Search** (3 protokol, setelah `EventContent_ClueSearchRoundComplete = 30053`):
  - `EventContent_ClueSearchInvestigate`, `EventContent_ClueSearchReveal`, `EventContent_ClueSearchBatchSubmit`
- **MiniGame Janken** (6 protokol, setelah `MiniGame_CCGBuyPerk = 35045`):
  - `MiniGame_JankenLobby`, `MiniGame_JankenSetEchelon`, `MiniGame_JankenEquipmentLevelUp`, `MiniGame_JankenEnterBattle`, `MiniGame_JankenEndBattle`, `MiniGame_JankenScoreReward`
- **Tactical Relay** (5 protokol):
  - `TacticalRelay_Lobby`, `TacticalRelay_RankingInfo`, `TacticalRelay_EnterBattle`, `TacticalRelay_EndBattle`, `TacticalRelay_GiveUp`

---

## Rekomendasi Penanganan Paling Efektif

1. **Segera implementasikan penuh**: Grup `Attachment_StudentFrame*` (Issue #3) dan `Character_AllocateEngraveNode` (Issue #1 / Mindscape Bloom).
2. **Tambahkan minimal no-op / stub response yang valid** untuk protokol telemetri/UI pasif (`Mission_NotifyUIEntered`, `ContentLog_BannerClickLog`, `SNS_PostRead`) agar interaksi biasa di lobby tidak pernah memicu `ErrorCode: 500`.
3. **Verifikasi nilai numerik enum pasti** dari dump `Protocol` (bukan menebak berurutan untuk grup baru di atas `54003` seperti `SNS_*`, `WelcomeCampaign_*`, `TacticalRelay_*`, `CharacterAdaptation_*`) sebelum mendaftarkannya ke `ProtocolData.cs`.
