# Issue #3 — Solusi Lapisan Handler, Service & Verifikasi (`Shittim-Server`)

Setelah lapisan model di `Schale` selesai, hubungkan ke handler jaringan, login sync, dan parcel resolver di `Shittim-Server`.

---

## 1. Tambah 3 Handler di `AttachmentHandler.cs`
**File**: `Shittim-Server/Core/NetworkProtocol/Handlers/AttachmentHandler.cs`

Tambahkan tiga endpoint mengikuti pola `EmblemList`, `EmblemAcquire`, dan `EmblemAttach`:

1. **`[ProtocolHandler(Protocol.Attachment_StudentFrameList)]`**
   - Query `db.GetAccountStudentFrames(account.ServerId).ToMapList(_mapper)`.
   - Kembalikan `AttachmentStudentFrameListResponse { StudentFrameDBs = ... }` (selalu list non-null, `[]` jika kosong).

2. **`[ProtocolHandler(Protocol.Attachment_StudentFrameAcquire)]`** *(memperbaiki crash protokol `46005`)*
   - Guard jika `req.UniqueIds == null || req.UniqueIds.Count == 0` -> langsung kembalikan `StudentFrameDBs = []`.
   - Ambil daftar `UniqueId` yang sudah dimiliki akun (`HashSet<long>`) agar **idempotent / bebas duplikat** jika client mengirim ID yang sudah ada.
   - Untuk setiap ID baru yang belum dimiliki (dedup via `Distinct()`), buat `StudentFrameDBServer { UniqueId = id, ReceiveDate = account.GameSettings.ServerDateTime() }`, simpan via `db.AddStudentFrames(...)` + `await db.SaveChangesAsync()`.
   - Kembalikan `AttachmentStudentFrameAcquireResponse { StudentFrameDBs = addedFrames.ToMapList(_mapper) }`.

3. **`[ProtocolHandler(Protocol.Attachment_StudentFrameAttach)]`**
   - Ambil `AccountAttachmentDBServer` milik akun (`db.GetAccountAttachments(account.ServerId).FirstOrDefault()`).
   - Jika belum ada (edge case akun lama), buat record baru dengan `AccountServerId = account.ServerId`.
   - Set `attachment.StudentFrameUniqueId = req.UniqueId;` -> `await db.SaveChangesAsync()`.
   - Kembalikan `AttachmentStudentFrameAttachResponse { AttachmentDB = attachment.ToMap(_mapper) }`.

---

## 2. Sertakan di `Account_LoginSync`
**File**: `Shittim-Server/Core/NetworkProtocol/Handlers/AccountHandler.cs` (setelah baris 594)

```csharp
response.AttachmentStudentFrameListResponse = new AttachmentStudentFrameListResponse
{
    StudentFrameDBs = db.GetAccountStudentFrames(account.ServerId).ToMapList(_mapper)
};
```

---

## 3. Dukung `ParcelType.StudentFrame` di Sistem Parcel

### a. `Shittim-Server/Services/ParcelHandler.cs`
- Tambahkan `case ParcelType.StudentFrame:` di switch distribusi parcel untuk memanggil `await parcelResolver.UpdateStudentFrame(parcel);`.

### b. `Shittim-Server/Services/ParcelResolver.cs`
- Tambahkan koleksi pelacak `public List<StudentFrameDBServer> StudentFrames { get; set; } = [];` (mirip `Emblems` / `IdCardBackgrounds`).
- Implementasikan `UpdateStudentFrame(ParcelResult parcel)`:
  - Cek apakah `db.GetAccountStudentFrames(Account.ServerId).Any(x => x.UniqueId == parcel.Id)` (jika sudah punya, skip agar tidak dobel).
  - Jika belum punya, tambahkan `StudentFrameDBServer` baru dengan `ReceiveDate = Account.GameSettings.ServerDateTime()` dan masukkan ke list `StudentFrames`.
- Di `FinalizeUpdates(...)` / `BuildParcelResult()`:
  - Isi `ParcelResult.StudentFrameDBs = mapper.Map<List<StudentFrameDB>>(StudentFrames);` jika tidak kosong.

Hasilnya: warning `[WRN] Unknown Parcel Type: 32` saat `Account_CheckNexon` / akun baru akan hilang sepenuhnya.

---

## 4. Rencana Verifikasi

1. **Startup & Auto-Migrasi DB Lama**:
   - Jalankan server terhadap file SQLite lama -> pastikan `SchemaReconciler` membuat tabel `StudentFrames` dan kolom `AccountAttachments.StudentFrameUniqueId` tanpa error.
2. **Test Buat Akun Baru**:
   - Masuk dengan akun baru -> pastikan tidak ada lagi log `[WRN] Unknown Parcel Type: 32`.
3. **Test Halaman Account Info / Profile**:
   - Buka **Account Info / Profile Details** di client `1.96.474931`.
   - Pastikan `Attachment_StudentFrameAcquire` (`46005`) merespons `200 OK` tanpa popup `"Server failed to process request"`.
4. **Test Pilih & Simpan Student Frame**:
   - Ganti Student Frame (`46006`), lalu relog -> pastikan Student Frame yang dipilih tetap terpasang (`Account_LoginSync` mengembalikan `AttachmentGetResponse.AccountAttachmentDB.StudentFrameUniqueId` dan `AttachmentStudentFrameListResponse.StudentFrameDBs`).
