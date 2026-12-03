# Issue #2 — Solusi Command Unlock All Memorial Lobby & UI Control Center

Pelapor meminta command untuk membuka semua Memorial Lobby sekaligus atau menggabungkannya dengan Give All items. Berikut hasil audit fitur yang sudah ada di codebase beserta peningkatan paling efektif.

---

## 1. Kondisi Saat Ini di Codebase

1. **Command sebenarnya SUDAH ada, tetapi tersembunyi dan belum terlihat hasilnya**:
   - `Shittim-Server/Commands/InventoryCommand.cs` (baris `78–80`) sudah mendukung:
     ```text
     !inventory add lobbies
     ```
   - Perintah ini memanggil `InventoryGM.AddAllMemoryLobbies` (`Shittim-Server/GameMasters/InventoryGM.cs:327-348`).
   - Karena bug `MemoryLobbyDBs` vs `MemoryLobbyIds` pada protokol `1.96`, menjalankan `!inventory add lobbies` saat ini memang mengisi tabel SQLite tetapi **tidak tampak di dalam game**!

2. **Tiga kekurangan implementasi saat ini**:
   - **Tidak memfilter `ProductionStep.Release`**: `InventoryGM.AddAllMemoryLobbies` (`InventoryGM.cs:332-344`) mengambil seluruh baris `MemoryLobbyExcelT` tanpa filter `x.ProductionStep == ProductionStep.Release` (berbeda dari `GiveAllCommand.cs:22` yang memfilter rilis resmi). Ini berisiko memasukkan data belum rilis / dummy ke akun.
   - **Tidak ada di `!unlockall`**: `Shittim-Server/Commands/UnlockAllCommand.cs` hanya menerima `campaign`, `story`, `weekdungeon`, `schooldungeon`, `battlepass`, dan `mission` — belum mencakup `lobbies` / `memorylobby`.
   - **Tidak ada tombol di Shittim Control Center**:
     - `ShittimControlCenter/src/js/pages/accounts.js` (baris `160–165`) dan `ShittimControlCenter/src/js/pages/inventory.js` (baris `21–26`) menyediakan tombol cepat `Give all` / `Max all` / `Unlock all`, tetapi **belum memiliki aksi cepat untuk Memorial Lobby**.

---

## 2. Solusi Paling Efektif

### a. Perketat Filter di `InventoryGM.AddAllMemoryLobbies`
**File**: `Shittim-Server/GameMasters/InventoryGM.cs` (baris `327–348`)

Filter agar hanya memasukkan Memorial Lobby yang berstatus rilis dan valid:
```csharp
var existingIds = context.GetAccountMemoryLobbies(account.ServerId)
    .Select(x => x.MemoryLobbyUniqueId)
    .ToHashSet();

var memoryLobbiesToAdd = memoryLobbyExcel
    .Where(x => x.ProductionStep == ProductionStep.Release && x.Id > 0 && !existingIds.Contains(x.Id))
    .Select(x => new MemoryLobbyDBServer(account.ServerId, x.Id))
    .ToArray();
```
*(Menggunakan `HashSet<long>` juga lebih cepat dibanding `.Any()` di dalam loop untuk 275 baris.)*

### b. Tambahkan Target `lobbies` / `memorylobby` ke `UnlockAllCommand.cs`
**File**: `Shittim-Server/Commands/UnlockAllCommand.cs`

- Tambahkan case `"lobbies"` / `"memorylobby"` / `"memoriallobby"` yang memanggil `InventoryGM.AddAllMemoryLobbies(...)`.
- Pertimbangkan juga untuk menyertakannya saat pengguna menjalankan `!unlockall all` (dan perbarui teks usage/help).
- **Catatan**: Sebaiknya **tetap sediakan** `!inventory add lobbies` (agar backward-compatible) sekaligus opsi di `!unlockall` atau `!giveall` sesuai preferensi pemain (jika dimasukkan ke `!giveall`, pastikan pesan output memberi tahu bahwa seluruh Memorial Lobby juga telah dibuka dan perlu relog agar client melakukan `Account_LoginSync`).

### c. Tambahkan Tombol Cepat di Shittim Control Center
**File**:
- `ShittimControlCenter/src/js/pages/accounts.js` (sekitar baris `160–165`)
- `ShittimControlCenter/src/js/pages/inventory.js` (sekitar baris `21–26`)

Tambahkan tombol **"Unlock All Memorial Lobbies"** yang memanggil command yang sama (`inventory add lobbies`) melalui API command Control Center, disertai notifikasi singkat bahwa pemain perlu relog jika sedang berada di dalam game agar `MemoryLobbyListResponse` tersinkronisasi ulang.
