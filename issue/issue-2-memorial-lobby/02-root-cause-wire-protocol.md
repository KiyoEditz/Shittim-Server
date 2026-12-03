# Issue #2 — Akar Masalah Wire Protocol & Bug Display Settings / Filter

## 1. Perubahan Skema JSON pada Client `1.96.474931`

Hasil inspeksi langsung terhadap `global-metadata.dat` client `1.96.474931` menunjukkan adanya **breaking change pada nama dan tipe field JSON** untuk daftar Memorial Lobby di **dua** kelas penting:

| Kelas | Versi Server Saat Ini (`Schale`) | Versi Client `1.96.474931` |
| --- | --- | --- |
| `MX.NetworkProtocol.MemoryLobbyListResponse` | `List<MemoryLobbyDB>? MemoryLobbyDBs` | **`List<long>? MemoryLobbyIds`** |
| `MX.GameLogic.Parcel.ParcelResultDB` | `List<MemoryLobbyDB>? MemoryLobbyDBs` | **`List<long>? MemoryLobbyIds`** |

Client `1.96` tidak lagi memakai objek pembungkus `MemoryLobbyDB` (`{ "MemoryLobbyUniqueId": 13010 }`) dalam list tersebut, melainkan langsung menerima array integer ID (`[13010, 23000, ...]`) dengan nama field **`MemoryLobbyIds`**.

---

## 2. Dampak Berantai di Sisi Client

### A. Mengapa Memorial Lobby Gagal Terdaftar Setelah Clear Bond Story
1. Saat pemain menyelesaikan Bond Story, `MomoTalkHandler.FavorSchedule` memanggil `ParcelHandler` -> `ParcelResolver.UpdateMemoryLobby` yang **berhasil menyimpan** `MemoryLobbyDBServer` ke database SQLite.
2. Namun `ParcelResolver.cs` (baris `67` dan `559–562`) memasukkan hasil tersebut ke `ParcelResultDB.MemoryLobbyDBs`.
3. JSON deserializer client `1.96` mengabaikan key `MemoryLobbyDBs` karena mencari **`MemoryLobbyIds`**. Akibatnya, client menganggap tidak ada Memorial Lobby baru yang diperoleh.

### B. Mengapa Tetap Tidak Muncul Meski Sudah Relog
1. Saat login ulang, `AccountHandler.LoginSync` (`AccountHandler.cs:462-465`) dan `MemoryLobbyHandler.List` (`MemoryLobbyHandler.cs:34`) mengirim:
   ```json
   "MemoryLobbyListResponse": {
     "MemoryLobbyDBs": [{ "MemoryLobbyUniqueId": 13010 }]
   }
   ```
2. Client `1.96` mencari field `MemoryLobbyIds`. Karena key tersebut tidak ada di JSON, client mendeserialisasi **`MemoryLobbyIds = null`**!
3. Client mengira pemain memiliki **0 Memorial Lobby**, sehingga ikon pink L2D tidak pernah muncul pada daftar pemilihan student lobby, dan tombol switch ke L2D tidak aktif.

### C. Mengapa Display Settings / Filter (`Have Recollection Lobby`) Macet Saat Menekan `Confirm`
1. Karena `MemoryLobbyListResponse.MemoryLobbyIds` bernilai **`null`** (bukan array kosong `[]` dan tidak berisi ID yang dimiliki), cache koleksi kepemilikan Memorial Lobby di sisi client berada dalam kondisi tidak valid / kosong total.
2. Saat pemain membuka **Display Settings**, mencentang **`Have Recollection Lobby`**, lalu menekan **`Confirm`**, logika filter client mengevaluasi daftar karakter terhadap koleksi Memorial Lobby yang `null` / 0 kecocokan, sehingga callback `Confirm` gagal menyelesaikan penutupan modal (stuck / exception internal client hingga relog).
3. Mengembalikan `MemoryLobbyIds` dengan tipe `List<long>` yang **selalu terinisialisasi (minimal `[]`, tidak pernah `null`)** langsung menyelesaikan kedua gejala sekaligus: registrasi/pemasangan L2D dan evaluasi filter Display Settings.

---

## 3. Lokasi Terdampak di Kode Saat Ini

| Proyek | File | Baris | Masalah |
| --- | --- | --- | --- |
| `Schale` | `Schale/MX/NetworkProtocol/NetworkProtocol.cs` | `4670–4674` | `MemoryLobbyListResponse` masih pakai `MemoryLobbyDBs` |
| `Schale` | `Schale/MX/GameLogic/Parcel/Parcel.cs` | `233` | `ParcelResultDB` masih pakai `MemoryLobbyDBs` |
| `Shittim-Server` | `Shittim-Server/Core/NetworkProtocol/Handlers/AccountHandler.cs` | `462–465` | `LoginSync` mengisi `MemoryLobbyDBs` |
| `Shittim-Server` | `Shittim-Server/Core/NetworkProtocol/Handlers/MemoryLobbyHandler.cs` | `34` | `MemoryLobby_List` mengisi `MemoryLobbyDBs` |
| `Shittim-Server` | `Shittim-Server/Services/ParcelResolver.cs` | `67`, `559–562` | `ParcelResult` mengisi `MemoryLobbyDBs` |
| `Shittim-Server` | `Shittim-Server/Commands/AccountDataCommand.cs` | `160`, `300` | Import/export akun membaca & menulis `MemoryLobbyDBs` |
