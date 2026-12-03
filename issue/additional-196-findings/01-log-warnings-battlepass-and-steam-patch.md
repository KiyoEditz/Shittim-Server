# Temuan Tambahan di Log `1.96` — Warning BattlePass & Steam Offline Patch

Selain akar masalah utama pada Issue #1, #2, dan #3, analisis penuh terhadap `log.txt` di `shittim-logs-2026-11-27-10-37-59.zip` dan `shittim-logs-2026-11-27-10-41-44.zip` mengungkap dua warning berulang yang sebaiknya ikut dirapikan.

---

## 1. `[WRN] [BillingHandler] No product found for BattlePassId: 1/2/3 among 0 candidates.`

### Bukti Log
Muncul berulang setiap kali client memanggil `Billing_PurchaseListByNexon` (`log.txt` baris `400–402`, `551–553`, `563–565`, `1114–1116`, `1343–1345`):
```text
[WRN] [BillingHandler] No product found for BattlePassId: 1 among 0 candidates.
[WRN] [BillingHandler] No product found for BattlePassId: 2 among 0 candidates.
[WRN] [BillingHandler] No product found for BattlePassId: 3 among 0 candidates.
```

### Akar Masalah
- Lokasi kode:
  - `Shittim-Server/Core/NetworkProtocol/Handlers/BillingHandler.cs`
  - `Shittim-Server/Core/NetworkProtocol/Handlers/AccountHandler.cs` (baris `547–577`)
- Kedua file mencari produk BattlePass dari `ProductExcelT` dengan syarat `x.ParcelType.Contains(ParcelType.ProductBattlePass)` (enum `28`).
- Hasil verifikasi langsung ke `ExcelDB.db` client `1.96.474931`:
  - `ProductExcelT` lengkap (`1625` baris, `complete = true`).
  - Jumlah baris yang memiliki `ParcelType.ProductBattlePass` (`28`) = **`0`**.
- Akibatnya, setiap akun yang sudah menjalankan `!unlockall battlepass` (membuka season `1`, `2`, `3`) akan selalu gagal memetakan `BattlePassProductPurchaseDB` dan membanjiri log dengan warning pada setiap request billing/login.

### Solusi Paling Efektif
1. Periksa tabel produk BattlePass di `ExcelDB.db` `1.96` (apakah dipindah ke `ProductMonthlyExcel` / `BattlePassInfoExcel` / `ShopCashExcelT` atau `ParcelType` baru seperti `ProductDailyRecord`/`ProductStreakRecord`).
2. Jika memang tidak ada kandidat di `ProductExcelT`, gunakan pemetaan langsung dari tabel `BattlePassInfoExcel` + `ShopCashExcel` (atau fallback `ProductId` yang sesuai) dan turunkan level log dari `LogWarning` ke `LogDebug` agar tidak membanjiri log produksi saat tidak ada produk toko aktif.
3. Ekstrak helper pemetaan BattlePass agar `AccountHandler.cs` dan `BillingHandler.cs` tidak menduplikasi logika yang sama.

---

## 2. Noise Log `matched 0 locations` pada `ClientSteamOfflinePatchService`

### Bukti Log
Saat startup, `Shittim-Server/Services/ClientSteamOfflinePatchService.cs` mencetak 7 baris warning `matched 0 locations` sebelum akhirnya melaporkan `Applied the Steam offline patch at 7 sites`.

### Akar Masalah
Service memindai semua signature patch (termasuk signature versi client lama) secara berurutan tanpa short-circuit berdasarkan `Name` patch yang sudah cocok pada versi client `1.96.474931`.

### Solusi Paling Efektif
Kelompokkan kandidat signature per `Name` (atau hentikan pencarian untuk `Name` tertentu begitu satu signature cocok) dan hanya log `[WRN]` jika **seluruh** kandidat untuk sebuah patch `Name` gagal cocok. Ini menghilangkan 7 false-positive warning di setiap startup log tanpa mengubah hasil patch.

---

## Navigasi Temuan Tambahan `1.96`

- **01 — Warning BattlePass & Steam Offline Patch** *(dokumen ini)*
- [02 — Audit 44 Protokol Client `1.96.474931` yang Belum Terdaftar](./02-missing-196-protocols-roadmap.md)
