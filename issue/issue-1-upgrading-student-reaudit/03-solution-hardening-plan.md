# Issue #1 Re-Audit — Solusi & Rencana Hardening Prioritas

Perbaikan disusun berdasarkan rasio dampak-ke-usaha tertinggi agar cepat diterapkan dan bebas regresi.

---

## Prioritas 1 (Wajib — Perbaikan Bug Crash Nyata)

### 1. Perbaiki `CharacterManager.PotentialGrowth`
**File**: `Shittim-Server/Managers/CharacterManager.cs` (baris `184–200`)
- Pastikan query karakter menyertakan `x.AccountServerId == account.ServerId` + null guard.
- Ganti akses dictionary langsung menjadi:
  ```csharp
  int currentLevel = targetCharacter.PotentialStats.GetValueOrDefault((int)growthReq.Type, 0);
  ```
- **Perbaiki argumen resep (baris `191`)**: kirim **`characterPotentialData`**, bukan `potentialStatExcels`!
- Setelah selesai memperbarui semua stat, perbarui referensi dictionary atau panggil `context.Characters.Update(targetCharacter)` (atau `context.Entry(targetCharacter).Property(x => x.PotentialStats).IsModified = true`) sebelum `SaveChangesAsync()`.

### 2. Perbaiki Akumulasi `ConsumeHandler`
**File**: `Shittim-Server/Services/ConsumeHandler.cs` (baris `137, 169, 201, 222, 226, 230`)
- Ganti `.TryAdd(serverId, stackCount)` menjadi indexer assignment `dict[serverId] = stackCount;` agar pemakaian berulang pada stack yang sama selalu mencerminkan sisa terakhir.
- Saat suatu item/equipment/furniture habis (`stackCount <= 0`), pindahkan ke `Removed*ServerIds` dan **hapus** dari `Used*ServerIdAndRemainingCounts` serta dari koleksi hasil DB yang dikembalikan (`_itemDBs` / `_equipmentDBs` / `_furnitureDBs`).

### 3. Daftarkan Protokol `Character_AllocateEngraveNode` (`2012`)
**File**: `Schale/MX/NetworkProtocol/ProtocolData.cs`, `NetworkProtocol.cs`, `CharacterHandler.cs`
- Periksa field persis `CharacterAllocateEngraveNodeRequest` & `CharacterAllocateEngraveNodeResponse` dari metadata client `1.96` serta tambahkan `EngraveFlagByTreeType` pada `CharacterDB` / `CharacterDBServer` (JSON column di `SchaleDataContext` -> auto-migrasi via `SchemaReconciler`).
- Implementasikan handler di `CharacterHandler.cs` agar interaksi dengan fitur **Mindscape Bloom** tidak menghasilkan `ErrorCode: 500`.

---

## Prioritas 2 (Sinkronisasi UI & Aturan Game)

### 4. Sinkronisasi Gold & `ConsumeResultDB` pada `EquipmentBatchGrowth`
**File**: `Shittim-Server/Managers/EquipmentManager.cs` (baris `150–221`)
- Hitung dan potong total biaya `CurrencyTypes.Gold` untuk EXP feeding (menyamai logika `EquipmentLevelUp` baris `107–113`) serta kembalikan `AccountCurrencyDB` terbaru pada response.
- Catat blueprint equipment yang habis/berkurang saat tier-up ke `ConsumeResultDB` (`UsedEquipmentServerIdAndRemainingCounts` / `RemovedEquipmentServerIds`) agar UI stok blueprint langsung akurat tanpa relog.

### 5. Tambah Level Cap Clamp pada `WeaponGrowth` & `CharacterGrowth`
**File**: `Shittim-Server/Managers/CharacterManager.cs` (baris `126–128` dan `246–248`)
- `WeaponGrowth`: clamp `resultLevel` ke `Math.Min(resultLevel, weaponExcel.MaxLevel[weapon.StarGrade - 1])` (dengan guard indeks `StarGrade >= 1 && StarGrade <= weaponExcel.MaxLevel.Count`).
- `CharacterGrowth`: clamp `targetCharacter.Level` ke `Math.Min(targetCharacter.Level, account.Level)`.

---

## Prioritas 3 (Defense-in-Depth)

### 6. Validasi Kepemilikan, Bounds & `EquipmentHandler.Lock`
- Tambahkan filter `x.AccountServerId == account.ServerId` dan null-check di seluruh query `CharacterManager.cs` dan `EquipmentManager.cs`.
- Tambahkan bounds check sebelum mengakses `.RecipeId[StarGrade - 1]` di `CharacterTranscendence` (baris `207`) dan `WeaponTranscendence` (baris `266`).
- Pada `EquipmentHandler.Lock` (`EquipmentHandler.cs:155-167`), tambahkan null-guard (`?? throw new WebAPIException(WebAPIErrorCode.EquipmentNotFound)`) agar tidak melempar null reference saat `TargetServerId` tidak ditemukan.

---

## Rencana Pengujian

1. Uji **Talent Unlock / Potential Growth** pada karakter baru (dari `!giveall`) dan karakter yang sudah di-`!max` -> pastikan tidak ada crash `KeyNotFoundException` dan resep terpotong sesuai grup potensi karakter.
2. Uji **Batch Growth Equipment** lintas 3 slot memakai enhancement stone yang sama sampai stack habis -> pastikan sisa stok di UI sesuai, tidak ada error, dan gold berkurang sinkron.
3. Uji **Weapon Growth** pada weapon 1★ dengan memberi material berlebih -> pastikan level berhenti di cap bintang 1★ (Lv.30).
4. Uji **Lock/Unlock Equipment** lalu relog -> pastikan status kunci bertahan.
5. Uji klik **Mindscape Bloom** di client `1.96` -> pastikan tidak muncul popup `ErrorCode: 500`.
