# Issue #3 — Opening Profile Page Error: Laporan & Bukti Log

- **GitHub Issue**: `KiyoEditz/Shittim-Server#3`
- **Status**: Open (Backlog)
- **Pelapor**: `Vacoz`
- **Versi Client / Server pada Log**: Blue Archive Steam `1.96.474931` / Shittim-Server `2026.20.7` (commit `82332ea`)
- **Lampiran Log**: `shittim-logs-2026-11-27-10-41-44.zip`

---

## 1. Gejala yang Dilaporkan

Saat pemain membuka halaman **Account Info / Profile Details**, game langsung menampilkan dialog error:

> `"Server failed to process request. Returning to the title screen."`

Pemain dipaksa kembali ke layar judul (force relog) setiap kali membuka halaman profil tersebut.

---

## 2. Bukti Log Server (`log.txt`)

Dari ekstraksi `shittim-logs-2026-11-27-10-41-44.zip` (`log.txt`), error terjadi berulang kali secara konsisten di tiga waktu berbeda dalam sesi yang sama:

### Kejadian 1 (baris 1243–1248)
```text
[17:34:47] [INF] ... POST /api/gateway ... Protocol: Attachment_EmblemAcquire (46002) -> 200 OK
[17:34:48] [ERR] Protocol "46005" doesn't have corresponding type registered
[17:34:48] [ERR] Error Response: {"Protocol":-1,"ErrorCode":500,...}
```

### Kejadian 2 (baris 1378–1381) & Kejadian 3 (baris 1489–1492)
Urutan kejadiannya identik:
1. Client mengirim `Attachment_EmblemAcquire` (`46002`) saat membuka layar profil -> server merespons `200 OK`.
2. Tepat setelahnya, client mengirim protokol **`46005`**.
3. Server tidak mengenali protokol `46005`, mengembalikan `Protocol: -1` dan `ErrorCode: 500`.
4. Client membaca `ErrorCode: 500` sebagai kegagalan fatal dan melempar pemain ke title screen.

---

## 3. Bukti Log Terkait Saat Login / Pembuatan Akun

Pada log yang sama (baris `149`), saat proses `Account_CheckNexon` / inisialisasi akun (`AccountService.CreateAccount`), tercatat peringatan berikut:

```text
[WRN] Unknown Parcel Type: 32
```

Peringatan ini berkaitan langsung dengan fitur yang sama: pada client `1.96.474931`, `ParcelType` bernilai `32` adalah **`StudentFrame`**, yang diberikan lewat `DefaultParcelExcelT` saat akun dibuat dan kemudian disinkronkan/diambil saat halaman Profile dibuka.

---

## 4. Navigasi Dokumen Issue #3

- **01 — Laporan & Bukti Log** *(dokumen ini)*
- [02 — Analisis Akar Masalah](./02-root-cause.md)
- [03 — Solusi Lapisan Model & Protokol (`Schale`)](./03-solution-schale-models.md)
- [04 — Solusi Lapisan Handler, Service & Verifikasi (`Shittim-Server`)](./04-solution-server-handlers.md)
