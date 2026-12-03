# Issue #2 — Solusi Perbaikan Protokol (`Schale` & `Shittim-Server`)

Tabel database SQLite `MemoryLobbies` (`MemoryLobbyDBServer`) **tidak perlu diubah** — data Memorial Lobby yang sudah didapat pemain sebelumnya akan langsung muncul secara otomatis begitu format serialisasi protokol diperbaiki.

---

## 1. Perubahan di Proyek `Schale`

### a. `Schale/MX/NetworkProtocol/NetworkProtocol.cs` (baris 4670–4674)
Ubah `MemoryLobbyListResponse` dari `List<MemoryLobbyDB>? MemoryLobbyDBs` menjadi `List<long> MemoryLobbyIds`:
```csharp
public class MemoryLobbyListResponse : ResponsePacket
{
    public override Protocol Protocol => Protocol.MemoryLobby_List;

    public List<long> MemoryLobbyIds { get; set; } = [];
}
```
> **Penting**: Inisialisasi default `= []` memastikan field tidak pernah ter-serialisasi sebagai `null` meskipun akun belum memiliki Memorial Lobby sama sekali (mencegah `NullReferenceException` pada modal filter client).

### b. `Schale/MX/GameLogic/Parcel/Parcel.cs` (baris 233)
Pada `ParcelResultDB`, ganti:
```csharp
public List<MemoryLobbyDB>? MemoryLobbyDBs { get; set; }
```
menjadi:
```csharp
public List<long>? MemoryLobbyIds { get; set; }
```

---

## 2. Perubahan di Proyek `Shittim-Server`

### a. `Shittim-Server/Core/NetworkProtocol/Handlers/AccountHandler.cs` (baris 462–465)
Pada `LoginSync`:
```csharp
response.MemoryLobbyListResponse = new MemoryLobbyListResponse
{
    MemoryLobbyIds = db.GetAccountMemoryLobbies(account.ServerId)
        .Select(x => x.MemoryLobbyUniqueId)
        .Distinct()
        .ToList()
};
```

### b. `Shittim-Server/Core/NetworkProtocol/Handlers/MemoryLobbyHandler.cs` (baris 32–36)
Pada handler `Protocol.MemoryLobby_List`:
```csharp
return new MemoryLobbyListResponse
{
    MemoryLobbyIds = db.GetAccountMemoryLobbies(account.ServerId)
        .Select(x => x.MemoryLobbyUniqueId)
        .Distinct()
        .ToList()
};
```

### c. `Shittim-Server/Services/ParcelResolver.cs` (baris 67 & 559–562)
Ubah pengisian hasil parcel Memorial Lobby dari `MemoryLobbyDBs` menjadi daftar ID `MemoryLobbyIds`:
```csharp
if (MemoryLobbies.Count > 0)
{
    ParcelResult.MemoryLobbyIds = MemoryLobbies
        .Select(x => x.MemoryLobbyUniqueId)
        .Distinct()
        .ToList();
}
```
*(Inisialisasi awal pada baris 67 juga diselaraskan ke `MemoryLobbyIds`.)*

### d. `Shittim-Server/Commands/AccountDataCommand.cs` (baris 159–161 & 298–301)
- **Export** (baris 298–301):
  ```csharp
  MemoryLobbyListResponse = new MemoryLobbyListResponse()
  {
      MemoryLobbyIds = context.GetAccountMemoryLobbies(account.ServerId)
          .Select(x => x.MemoryLobbyUniqueId)
          .Distinct()
          .ToList(),
  },
  ```
- **Import** (baris 159–161):
  ```csharp
  context.MemoryLobbies.RemoveRange(context.MemoryLobbies.Where(x => x.AccountServerId == connection.AccountServerId));
  var memoryLobbyData = (accountLoginSyncData.MemoryLobbyListResponse?.MemoryLobbyIds ?? [])
      .Distinct()
      .Select(id => new MemoryLobbyDBServer(connection.AccountServerId, id))
      .ToArray();
  context.AddMemoryLobbies(connection.AccountServerId, memoryLobbyData);
  ```

---

## 3. Rencana Verifikasi

1. **Test Akun Existing (`Vacoz` / akun yang sudah clear Bond Story Yuuka & Airi)**:
   - Login ulang -> cek payload `Account_LoginSync` mengandung `MemoryLobbyListResponse.MemoryLobbyIds: [13010, 23000, ...]`.
   - Buka menu pemilihan student lobby -> ikon pink L2D harus langsung muncul di kartu Yuuka dan Airi (Band), dan mode L2D bisa diaktifkan.
2. **Test Clear Bond Story Baru**:
   - Selesaikan satu Bond Story baru melalui MomoTalk (`MomoTalk_FavorSchedule`) -> pastikan `ParcelResultDB.MemoryLobbyIds` berisi ID baru tersebut dan Memorial Lobby langsung bisa dipasang **tanpa perlu relog**.
3. **Test Display Settings / Filter**:
   - Buka Lobby Student -> klik `Display Settings` -> centang `Have Recollection Lobby` -> klik `Confirm`.
   - Uji pada dua kondisi: (a) akun punya 0 Memorial Lobby (`MemoryLobbyIds: []`), dan (b) akun punya >= 1 Memorial Lobby. Pastikan tombol `Confirm` menutup modal secara normal tanpa hang.
