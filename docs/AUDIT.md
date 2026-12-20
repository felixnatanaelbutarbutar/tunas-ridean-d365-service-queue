# Audit Criteria & Governance — Tunas Ridean Workshop Service Queue

## Audit states

- **PASS:** Seluruh 21 dokumen kanonis & 4 companion lengkap, zero hard fail, seluruh test inti & build D365 lulus dengan bukti teramati.
- **PASS_WITH_WARNINGS:** Zero hard fail, seluruh build & automated tests lulus, terdapat item `Unresolved` yang terdokumentasi jelas karena dependensi eksternal (mis. API IDMS produksi belum tersedia per Catatan #9).
- **BLOCKED:** Terdapat prasyarat kritis yang belum terverifikasi atau belum dibangun sehingga kesiapan rilis belum dapat dinilai.
- **FAIL:** Ditemukan hard fail (build gagal, pelanggaran privasi Monitor TV, secret bocor, atau klaim palsu tanpa bukti).

## Scoring rubric

1. **Kelengkapan Struktur Dokumentasi (20%):** Tepat 21 file kanonis di `docs/` + 4 companion di `planning/architect-docs-engine/`, semua heading wajib & link valid.
2. **Ketepatan Domain & Edge Cases E1–E11 (30%):** Seluruh aturan bisnis Tunas Ridean terpetakan, terimplementasi, dan teruji.
3. **Kepatuhan Platform Dynamics 365 & .NET (25%):** `net462` strong-name signed Plugins, Custom APIs, dual-mode Web Resources, dan valid `pac solution pack` ZIP.
4. **Keamanan, Privasi & UX Operasional (25%):** Isolasi PII Monitor TV (`NFR-004`), Gate Out Retail/Fleet (`THREAT-003`), lock E6 (`THREAT-005`), dan UX responsif tanpa klaim tak terbukti.

## Hard fails

- Kebocoran PII pelanggan/kendaraan IDMS pada payload atau DOM Monitor TV (`THREAT-002`).
- Retail customer belum lunas dapat melewati Gate Out (`THREAT-003`).
- Double-assignment tiket oleh 2 SA secara simultan (`THREAT-005`).
- Secret, token, atau password nyata tercetak di repositori.
- Menandai test/kontrol `Pass` atau `Done` tanpa bukti eksekusi nyata.

## Human review

Peninjauan akhir wajib dilakukan oleh kandidat (Felix Natanael Butarbutar) sebelum mengirim link GitHub publik ke HR MSBU (`novitrianti@msbu.co.id`, `theodora@msbu.co.id`) dan oleh tim teknis MSBU / Tunas Ridean saat evaluasi teknis.
