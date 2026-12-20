# Runtime AI & Prompts - Tunas Ridean Workshop Service Queue

## Runtime AI inventory

- **Not applicable (Observed):** Produk **Sistem Antrian Service Bengkel Tunas Ridean** ini **tidak** menggunakan LLM, model generatif, atau autonomous agent pada runtime produksinya. Pemanggilan suara menggunakan deterministic template interpolation (`QueueBusinessRules.BuildVoiceAnnouncementText`) yang dibacakan oleh Web Speech API (`id-ID`).

## Prompt and developer patterns

- **Not applicable:** Tidak ada runtime system prompt, tool-calling agent, atau RAG pipeline di dalam aplikasi antrian bengkel.
- **Observed (Template TTS Deterministik):** Kalimat panggilan suara dikontrol penuh melalui template tervalidasi di Master Cabang (`tr_branch.tr_calltemplate` dan `tr_paymentcalltemplate`) dengan placeholder tetap `{QueueSpoken}`, `{PlateSpoken}`, `{CounterNumber}` sehingga tidak ada generasi teks bebas yang berisiko halusinasi di ruang tunggu customer.

## Trust and evaluation

- **Not applicable:** Karena tidak ada runtime LLM, evaluasi prompt injection atau agent hallucination tidak berlaku pada aplikasi runtime.
- **Proposed (Pengamanan Template):** Input nomor polisi dibersihkan oleh `QueueBusinessRules.FormatPlateDisplay` (hanya alfanumerik `A-Z0-9` dan spasi) sebelum disisipkan ke kalimat TTS untuk mencegah penyuntikan karakter aneh atau kalimat tidak pantas melalui input nopol.

## Not applicable or unresolved

- **Not applicable:** Seluruh kontrol OWASP LLM01/LLM06 untuk runtime agent tidak berlaku pada sistem ini. Bila di masa depan Tunas Ridean menambahkan Copilot Studio / AI Assistant di Dynamics 365 untuk estimasi waktu tunggu berbasis histori bengkel, dokumen ini dan `SECURITY.md` wajib diperbarui sebelum implementasi.
