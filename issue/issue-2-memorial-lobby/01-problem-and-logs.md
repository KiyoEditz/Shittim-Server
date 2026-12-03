# Issue #2 — Memorial Lobby Issue: Laporan, Bukti Log & Cek ExcelDB

- **GitHub Issue**: `KiyoEditz/Shittim-Server#2`
- **Status**: Open (Backlog)
- **Pelapor**: `Vacoz`
- **Versi Client / Server pada Log**: Blue Archive Steam `1.96.474931` / Shittim-Server `2026.20.7` (commit `82332ea`)
- **Lampiran Log**: `shittim-logs-2026-11-27-10-37-59.zip`

---

## 1. Tiga Poin yang Dilaporkan

1. **Memorial Lobby tidak terdaftar / tidak bisa dipasang** meskipun pemain sudah menyelesaikan Bond Story yang dipersyaratkan (diuji oleh pelapor pada **Yuuka OG** dan **Airi (Band)**).
   - Di screenshot pelapor, `Airi (Band) [1]` dan `Yuuka [2]` bisa dipilih sebagai karakter lobby biasa (2D standing), tetapi **tidak memiliki ikon pink L2D Recollection Lobby** dan tidak dapat beralih ke mode Memorial Lobby.
2. **Bug Display Settings / Filter untuk Memorial Lobby**:
   - Saat membuka `Display Settings` -> mencentang filter `Have Recollection Lobby` -> tombol **`Confirm` tidak bisa ditekan / macet sampai relog**.
3. **Permintaan Fitur (Feature Request)**:
   - Meminta adanya command untuk membuka semua Memorial Lobby sekaligus atau menggabungkannya dengan command Give All items.

---

## 2. Bukti Log Server (`log.txt`)

Dari `shittim-logs-2026-11-27-10-37-59.zip` (`log.txt`):
- `MomoTalk_FavorSchedule` terpanggil dengan status **`200 OK`** (tanpa error SQL maupun exception).
- `Scenario_LobbyStudentChange` (baris `861`) terpanggil dengan status **`200 OK`** saat pelapor memilih Airi (Band) dan Yuuka ke slot lobby.
- Tidak ada HTTP 500 maupun exception pada `MemoryLobbyHandler`, `MomoTalkHandler`, atau `ParcelResolver`. Artinya masalah bukan crash backend, melainkan **ketidakcocokan kontrak JSON (wire protocol)** antara server dan client `1.96`.

---

## 3. Verifikasi Data `ExcelDB.db` (`1.96.474931`)

Hasil inspeksi langsung terhadap `ExcelDB.db` memastikan data master **lengkap dan bukan penyebab masalah**:

- **`AcademyFavorScheduleExcelT`**: `1141 / 1141` baris (`complete = true`).
  - `Yuuka_default` (`13010`), `ScheduleId = 130101` (`FavorRank = 1`): memiliki reward `[Currency:3 x20, MemoryLobby:13010 x1]`.
  - `Airi_default` (`23000`), `ScheduleId = 230006` (`FavorRank = 6`): memiliki reward `[Currency:3 x80, MemoryLobby:23000 x1]`.
- **`MemoryLobbyExcelT`**: `275 / 275` baris (`complete = true`).
- Di sisi server, `MomoTalkHandler.FavorSchedule` (`MomoTalkHandler.cs:167-232`) -> `ParcelResolver.UpdateMemoryLobby` (`ParcelResolver.cs:240-258`) **sudah benar** menyimpan baris `MemoryLobbyDBServer` ke SQLite.

---

## 4. Navigasi Dokumen Issue #2

- **01 — Laporan, Bukti Log & Cek ExcelDB** *(dokumen ini)*
- [02 — Akar Masalah Wire Protocol (`MemoryLobbyDBs` -> `MemoryLobbyIds`) & Bug Filter](./02-root-cause-wire-protocol.md)
- [03 — Solusi Perbaikan Protokol (`Schale` & `Shittim-Server`)](./03-solution-protocol-fix.md)
- [04 — Solusi Command Unlock All Memorial Lobby & Tombol Control Center](./04-solution-unlock-command-and-ui.md)
