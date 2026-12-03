# Issue #3 — Analisis Akar Masalah

## Ringkasan Akar Masalah

Client Blue Archive `1.96.474931` menambahkan fitur profil baru bernama **Student Frame** (`Attachment_StudentFrame*` dan `ParcelType.StudentFrame`). Seluruh definisi protokol, model DTO, entity database, dan handler untuk fitur ini belum ada di proyek `Schale` maupun `Shittim-Server`.

Saat pemain membuka halaman **Account Info / Profile**, client otomatis memanggil endpoint sinkronisasi & klaim Student Frame (`46005` — `Attachment_StudentFrameAcquire`). Karena ID `46005` tidak terdaftar pada enum `Protocol`, router gateway langsung melempar error `ErrorCode: 500`.

---

## Perbandingan Client `1.96.474931` vs Server Saat Ini

Seluruh temuan berikut diverifikasi langsung dari `global-metadata.dat` client `1.96.474931` (metadata v31) dan kode sumber `Schale`/`Shittim-Server`.

### 1. Protokol Attachment yang Hilang (`ProtocolData.cs`)

Di `Schale/MX/NetworkProtocol/ProtocolData.cs` (baris 482–486), grup `Attachment_*` berhenti di `46003`:

| Protokol | ID | Status di Server | Keterangan |
| --- | --- | --- | --- |
| `Attachment_Get` | `46000` | Ada | Ambil attachment profil aktif |
| `Attachment_EmblemList` | `46001` | Ada | Daftar emblem yang dimiliki |
| `Attachment_EmblemAcquire` | `46002` | Ada | Klaim emblem baru |
| `Attachment_EmblemAttach` | `46003` | Ada | Pasang emblem ke profil |
| `Attachment_StudentFrameList` | `46004` | **Hilang** | Daftar Student Frame yang dimiliki |
| `Attachment_StudentFrameAcquire` | `46005` | **Hilang (Penyebab Crash)** | Klaim Student Frame saat buka Profile |
| `Attachment_StudentFrameAttach` | `46006` | **Hilang** | Pasang Student Frame ke profil |

### 2. Struktur Packet Request & Response (`NetworkProtocol.cs`)

Berdasarkan refleksi tipe di `global-metadata.dat` client `1.96.474931`:

- `AttachmentStudentFrameListRequest` -> tanpa field tambahan
- `AttachmentStudentFrameListResponse` -> `List<StudentFrameDB>? StudentFrameDBs`
- `AttachmentStudentFrameAcquireRequest` -> `List<long>? UniqueIds`
- `AttachmentStudentFrameAcquireResponse` -> `List<StudentFrameDB>? StudentFrameDBs`
- `AttachmentStudentFrameAttachRequest` -> `long UniqueId`
- `AttachmentStudentFrameAttachResponse` -> `AccountAttachmentDB? AttachmentDB`

### 3. Perubahan Model & Field yang Hilang

| Tipe / File Saat Ini | Field yang Diminta Client `1.96.474931` | Status Saat Ini |
| --- | --- | --- |
| `Schale/MX/GameLogic/DBModel/DBModel.cs` | `StudentFrameDB` (`UniqueId`, `ReceiveDate`, `Type = ParcelType.StudentFrame`) | **Belum ada** |
| `AccountAttachmentDB` (`DBModel.cs:88-92`) | `long StudentFrameUniqueId` (di samping `AccountId`, `EmblemUniqueId`) | **Hilang** |
| `AccountAttachmentDBServer` (`AccountAttachmentDB.cs:6-20`) | `long StudentFrameUniqueId` | **Hilang** |
| `AccountLoginSyncResponse` (`NetworkProtocol.cs` & `AccountHandler.cs:586-594`) | `AttachmentStudentFrameListResponse? AttachmentStudentFrameListResponse` | **Hilang** |
| `ParcelResultDB` (`Schale/MX/GameLogic/Parcel/Parcel.cs:207-244`) | `List<StudentFrameDB>? StudentFrameDBs` | **Hilang** |
| `ParcelType` (`Schale/FlatData/ParcelType.cs`) | `StudentFrame = 32` (dan `ProductStreakRecord = 33`) | Berhenti di `ProductDailyRecord = 31` |

### 4. Penyebab Warning `Unknown Parcel Type: 32`

Saat pembuatan akun baru, `AccountService.CreateAccount` (`Shittim-Server/Services/AccountService.cs:32-38`) memproses `DefaultParcelExcelT` yang berisi hadiah awal bertipe `32` (`StudentFrame`). Karena `ParcelHandler.cs` dan `ParcelResolver.cs` tidak punya `case ParcelType.StudentFrame`, item tersebut diabaikan dan mencetak `[WRN] Unknown Parcel Type: 32`.

---

## Kenapa Hanya Menambahkan Stub untuk `46005` Tidak Cukup?

Jika hanya `46005` yang dibuat stub kosong:
1. Pemain tetap akan crash (`ErrorCode: 500`) begitu mencoba **mengganti** Student Frame (`46006`) atau **memuat daftar** frame (`46004`).
2. `Account_LoginSync` tidak mengirim `AttachmentStudentFrameListResponse` dan `AccountAttachmentDB` tidak menyimpan `StudentFrameUniqueId`, sehingga pilihan frame pemain akan hilang tiap relog.
3. Hadiah `ParcelType.StudentFrame` dari `DefaultParcelExcelT` atau sistem lain tetap menghasilkan warning `Unknown Parcel Type: 32`.

Oleh karena itu, solusi paling efektif adalah mengimplementasikan seluruh jalur `StudentFrame` secara utuh mengikuti pola `Emblem` yang sudah ada.
