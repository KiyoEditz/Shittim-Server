# Issue #3 — Solusi Lapisan Model & Protokol (`Schale`)

Implementasi fitur `StudentFrame` sebaiknya mencerminkan persis pola `Emblem` (`EmblemDB`, `EmblemDBServer`, `AttachmentEmblem*`), sehingga konsisten, minimal risiko regresi, dan langsung kompatibel dengan `SchemaReconciler`.

---

## 1. Tambah Enum `ParcelType`
**File**: `Schale/FlatData/ParcelType.cs`

Tambahkan dua nilai enum `1.96.474931` setelah `ProductDailyRecord = 31`:
```csharp
ProductDailyRecord = 31,
StudentFrame = 32,
ProductStreakRecord = 33,
```

---

## 2. Daftarkan Protokol Attachment Baru
**File**: `Schale/MX/NetworkProtocol/ProtocolData.cs` (setelah baris 485)

```csharp
Attachment_Get = 46000,
Attachment_EmblemList = 46001,
Attachment_EmblemAcquire = 46002,
Attachment_EmblemAttach = 46003,
Attachment_StudentFrameList = 46004,
Attachment_StudentFrameAcquire = 46005,
Attachment_StudentFrameAttach = 46006,
```

---

## 3. Tambah Packet Request/Response & Field Sync
**File**: `Schale/MX/NetworkProtocol/NetworkProtocol.cs`

1. Tambahkan 6 class packet baru tepat di bawah `AttachmentEmblemAttachResponse`:
```csharp
public class AttachmentStudentFrameListRequest : RequestPacket
{
    public override Protocol Protocol => Protocol.Attachment_StudentFrameList;
}

public class AttachmentStudentFrameListResponse : ResponsePacket
{
    public override Protocol Protocol => Protocol.Attachment_StudentFrameList;
    public List<StudentFrameDB>? StudentFrameDBs { get; set; }
}

public class AttachmentStudentFrameAcquireRequest : RequestPacket
{
    public override Protocol Protocol => Protocol.Attachment_StudentFrameAcquire;
    public List<long>? UniqueIds { get; set; }
}

public class AttachmentStudentFrameAcquireResponse : ResponsePacket
{
    public override Protocol Protocol => Protocol.Attachment_StudentFrameAcquire;
    public List<StudentFrameDB>? StudentFrameDBs { get; set; }
}

public class AttachmentStudentFrameAttachRequest : RequestPacket
{
    public override Protocol Protocol => Protocol.Attachment_StudentFrameAttach;
    public long UniqueId { get; set; }
}

public class AttachmentStudentFrameAttachResponse : ResponsePacket
{
    public override Protocol Protocol => Protocol.Attachment_StudentFrameAttach;
    public AccountAttachmentDB? AttachmentDB { get; set; }
}
```

2. Pada `AccountLoginSyncResponse`, tambahkan properti tepat setelah `AttachmentEmblemListResponse`:
```csharp
public AttachmentStudentFrameListResponse? AttachmentStudentFrameListResponse { get; set; }
```

---

## 4. Tambah DTO `StudentFrameDB`, `AccountAttachmentDB`, & `ParcelResultDB`

### a. `Schale/MX/GameLogic/DBModel/DBModel.cs`
- Tambahkan `StudentFrameUniqueId` pada `AccountAttachmentDB` (baris 88–92):
```csharp
public class AccountAttachmentDB
{
    public long AccountId { get; set; }
    public long EmblemUniqueId { get; set; }
    public long StudentFrameUniqueId { get; set; }
}
```
- Tambahkan `StudentFrameDB` (mengikuti struktur `EmblemDB`):
```csharp
public class StudentFrameDB : ParcelBase
{
    public override ParcelType Type => ParcelType.StudentFrame;
    public long UniqueId { get; set; }
    public DateTime ReceiveDate { get; set; }
    [JsonIgnore]
    public override IEnumerable<ParcelInfo>? ParcelInfos { get; }
}
```

### b. `Schale/MX/GameLogic/Parcel/Parcel.cs`
- Tambahkan pada `ParcelResultDB` (sekitar baris 233–244):
```csharp
public List<StudentFrameDB>? StudentFrameDBs { get; set; }
```

---

## 5. Tambah Entity EF Core, Relasi, & AutoMapper

### a. File Baru: `Schale/Data/GameModel/UserModel/StudentFrameDB.cs`
Tirukan persis struktur `Schale/Data/GameModel/UserModel/EmblemDB.cs`:
- Entity `StudentFrameDBServer : ParcelBase` (`AccountServerId`, `[Key] ServerId`, `UniqueId`, `ReceiveDate`, `Type => ParcelType.StudentFrame`).
- Extension `GetAccountStudentFrames(this SchaleDataContext context, long accountId)` dan `AddStudentFrames(this SchaleDataContext context, long accountId, params StudentFrameDBServer[] frames)`.

### b. `Schale/Data/GameModel/UserModel/AccountAttachmentDB.cs`
- Tambahkan `public long StudentFrameUniqueId { get; set; }` pada `AccountAttachmentDBServer` (setelah baris 19).

### c. `Schale/Data/GameModel/UserModel/AccountDB.cs`
- Tambahkan koleksi navigasi `internal virtual ICollection<StudentFrameDBServer> StudentFrames { get; }` (sekitar baris 21) dan inisialisasi `StudentFrames = new List<StudentFrameDBServer>();` di konstruktor (sekitar baris 78).

### d. `Schale/Data/SchaleDataContext.cs`
- Baris 32: tambahkan `public DbSet<StudentFrameDBServer> StudentFrames { get; set; }`
- Baris 139 (`ConfigureAccountRelationships`): tambahkan
  `accountEntity.HasMany(x => x.StudentFrames).WithOne(x => x.Account).HasForeignKey(x => x.AccountServerId).IsRequired();`
- Baris 217 (`ConfigureUserDataModels`): tambahkan
  `modelBuilder.Entity<StudentFrameDBServer>().Property(x => x.ServerId).ValueGeneratedOnAdd();`

### e. `Schale/MappingProfiles/Mapping.cs`
- Baris 83 (`ConfigureUserDataMappings`): tambahkan `CreateMap<StudentFrameDBServer, StudentFrameDB>();`
- (Opsional pada `ConfigureReverseMappings` jika digunakan import/export): `CreateMap<StudentFrameDB, StudentFrameDBServer>();`

---

## Catatan Migrasi SQLite

Tidak diperlukan skrip migrasi manual untuk database pengguna yang sudah ada. Saat startup, `Shittim-Server/CLI/GameServer.cs` (baris 202) mengeksekusi `SchemaReconciler.ReconcileAsync(context)` yang otomatis mendeteksi dan menambahkan tabel baru `StudentFrames` serta kolom baru `AccountAttachments.StudentFrameUniqueId` dari model EF Core.
