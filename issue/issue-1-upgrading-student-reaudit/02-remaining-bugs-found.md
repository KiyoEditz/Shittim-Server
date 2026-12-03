# Issue #1 Re-Audit — Daftar 6 Bug & Edge Case Tersisa

Berikut 6 masalah yang masih ada pada kode sumber saat ini di jalur upgrade student, diurutkan berdasarkan tingkat keparahan.

---

## 1. [HIGH] `CharacterManager.PotentialGrowth` Salah Argumen Resep & Rawan `KeyNotFoundException`
**File**: `Shittim-Server/Managers/CharacterManager.cs` (baris `186–196`)

Ada tiga cacat sekaligus di fungsi ini:
1. **Salah variabel ke lookup resep (baris `190–191`)**:
   - Baris `190` mengambil `characterPotentialData = potentialStatExcels.GetCharacterPotentialByGroupId(potentialExcel.PotentialStatGroupId);`
   - Namun baris `191` justru mengirim **`potentialStatExcels` (seluruh tabel Excel)** alih-alih `characterPotentialData` ke `CharacterService.GetIngredientRecipeListByPotentialLevel(...)`! Akibatnya pencarian resep bisa salah total atau crash saat pemain meng-upgrade Talent Unlock (Potential Growth).
2. **Akses dictionary tanpa `TryGetValue` (baris `188`)**:
   - `targetCharacter.PotentialStats[(int)growthReq.Type]` akan melempar `KeyNotFoundException` jika key tidak ada (misalnya pada karakter dari `!giveall` atau setelah `!max` melewati `IsUnnecessaryStat`).
3. **Mutasi dictionary in-place tanpa menandai perubahan di EF Core**:
   - Memodifikasi `targetCharacter.PotentialStats` langsung di tempat tanpa `context.Characters.Update(targetCharacter)` atau mengganti referensi dictionary berisiko membuat change tracker EF Core tidak menyimpan perubahan ke SQLite.

---

## 2. [MEDIUM] `ConsumeHandler` Menggunakan `.TryAdd(...)` Sehingga Sisa Stack Basi & Bentrok dengan `Removed*`
**File**: `Shittim-Server/Services/ConsumeHandler.cs` (baris `137, 169, 201, 222, 226, 230`)

Saat satu transaksi memproses beberapa `ConsumeRequestDB` sekaligus (contoh paling sering: `Equipment_BatchGrowth` yang meng-upgrade beberapa slot memakai stack batu enhancement yang sama):
- `UsedItemServerIdAndRemainingCounts.TryAdd(id, remaining)` (serta Equipment/Furniture) **menolak update kedua** untuk `ServerId` yang sama, sehingga client menerima jumlah sisa stack yang salah (nilai setelah konsumsi pertama saja).
- Jika pada konsumsi berikutnya stack mencapai `0`, `ServerId` tersebut masuk ke `Removed*ServerIds` **sekaligus tetap tercatat** di `Used*ServerIdAndRemainingCounts`, menyebabkan state inventory client desync sampai relog.

---

## 3. [MEDIUM] `EquipmentManager.EquipmentBatchGrowth` Tidak Memotong Gold & Tidak Melaporkan Blueprint Terpakai
**File**: `Shittim-Server/Managers/EquipmentManager.cs` (baris `150–221`)

1. **Tidak memotong Gold (`CurrencyTypes.Gold`)** untuk biaya EXP feeding (berbeda dengan `EquipmentLevelUp` pada baris `107–113`). Saldo gold di client akan berkurang di memori lokal tetapi tidak berubah di server hingga relog.
2. **Blueprint tier-up tidak masuk ke `ConsumeResultDB`**: konsumsi blueprint via `parcelHandler.BuildParcel(..., isConsume: true)` tidak dicatat ke `ConsumeResultDB.UsedEquipmentServerIdAndRemainingCounts` / `RemovedEquipmentServerIds` (berbeda dengan `EquipmentTierUp` di baris `139–145`), sehingga tampilan stok blueprint di UI upgrade bisa tidak sinkron.

---

## 4. [MEDIUM] Tidak Ada Batas Level Cap di `WeaponGrowth` & `CharacterGrowth`
**File**: `Shittim-Server/Managers/CharacterManager.cs` (baris `126–128` dan `246–248`)

- `WeaponGrowth` tidak meng-clamp `resultLevel` terhadap `CharacterWeaponExcel.MaxLevel[weapon.StarGrade - 1]`, sehingga weapon bintang 1★ (maks Lv.30) secara teknis dapat melewati batas level bintangnya jika menerima EXP berlebih.
- `CharacterGrowth` tidak meng-clamp `targetCharacter.Level` terhadap `account.Level`.

---

## 5. [LOW–MEDIUM] Celah Validasi Kepemilikan, Null, Indeks Array & `EquipmentHandler.Lock`
- **Kurang filter `AccountServerId` & null check**:
  - `CharacterManager.cs` baris `82, 98, 118, 140, 184, 205`
  - `EquipmentManager.cs` baris `90, 124, 163, 201`
  Tidak memeriksa `x.AccountServerId == account.ServerId` dan langsung mengakses properti tanpa memastikan entitas `!= null`.
- **Risiko `ArgumentOutOfRangeException` saat sudah max bintang**:
  - `CharacterTranscendence` (`CharacterManager.cs:207`) dan `WeaponTranscendence` (`CharacterManager.cs:266`) mengindeks `.RecipeId[StarGrade - 1]` tanpa mengecek batas panjang list.
- **`EquipmentHandler.Lock` tanpa null-check**:
  - `Shittim-Server/Core/NetworkProtocol/Handlers/EquipmentHandler.cs` (baris `155–167`) memanggil `equipment.ToMap(_mapper)` tanpa memeriksa `equipment == null` (catatan: berdasarkan metadata client `1.96`, `EquipmentDB` memang tidak memiliki kolom `IsLocked` sehingga tidak perlu menambah field baru di wire).

---

## 6. [HIGH — Kompatibilitas Client `1.96`] Protokol Upgrade Baru `Character_AllocateEngraveNode` (`2012`) Belum Ada
Dari diff `global-metadata.dat` client `1.96.474931`, terdapat protokol upgrade student baru:
- **`Character_AllocateEngraveNode`** (berada tepat setelah `Character_PotentialGrowth = 2011`, sebelum `Equipment_List = 3000`, yakni ID **`2012`**) untuk fitur **Mindscape Bloom** (`CharacterDB.EngraveFlagByTreeType`).
- Di layar student client `1.96` (terlihat jelas di screenshot pelapor Issue #1, tombol bulat *Mindscape Bloom* di samping karakter), jika pemain mengklik upgrade Mindscape Bloom maka server akan membalas `ErrorCode: 500` karena protokol `2012` belum terdaftar di `ProtocolData.cs`.
