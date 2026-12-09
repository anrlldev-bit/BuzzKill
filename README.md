# BuzzKill: The Ultimate Mosquito Hunter

Game 3D orang pertama bergaya blocky ala Roblox, "Tepuk Nyamuk Simulator". Pemain berburu nyamuk di sebuah rumah, mengumpulkan gold, membeli alat, dan melawan boss. Semua model 3D dibuat sendiri di Blender, semua suara disintesis lewat kode, dan seluruh antarmuka dibangun dari kode C#.

![Menu utama](docs/screenshots/02-game/01-main-menu.png)

| | |
|---|---|
| Engine | Unity 2022.3.62f1 (URP) |
| Model | Blender 5.0, 52 model |
| Kontrol | Mouse dan keyboard |
| Platform | Windows 64-bit |

## Cara menjalankan

**Langsung main.** Unduh `BuzzKill-Windows.zip`, ekstrak, jalankan `BuzzKill.exe`. Folder `Build/` berisi hasil build yang sama.

**Dari Unity.** Buka folder ini di Unity Hub (versi 2022.3.62f1), buka `Assets/BuzzKill/Scenes/BuzzKill.unity`, lalu tekan Play. Scene sengaja kosong, game dirakit oleh kode saat Play.

**Build ulang dan tes otomatis.**

```
bash build.sh
bash build.sh test
```

Tes otomatis menjalankan game sungguhan, memeriksa 42 hal, dan menyimpan screenshot HD ke `docs/screenshots/02-game/`.

## Kontrol

| Tombol | Fungsi |
|---|---|
| Mouse | Melihat sekeliling, klik untuk memukul |
| Ayunan mouse cepat | Critical hit |
| Klik kiri + kanan atau `F` (tangan kosong) | Clap |
| `1` sampai `5` | Ganti alat |
| `G` | Tangan kosong |
| `R` | Isi ulang alat |
| `Q` / `V` | Obat / vitamin |
| `E` | Berinteraksi (pintu, shop, lapak jentik) |
| `Shift` / `Space` | Lari / lompat |
| `Tab` | Smartwatch |
| `Esc` | Pause |

## Isi game

- 7 stage: Bedroom, Living Room, Kitchen, Bathroom, Backyard, Garden, Final Challenge.
- Nyamuk biasa, lalat, nyamuk malaria dan demam berdarah, anomali (Ghost, Golden, Bloated, Glitch), dan boss (Giant Mosquito, Mosquito Queen, Swarm Commander).
- Alat: tangan kosong, Plastic Swatter, Electric Racket, Mosquito Spray, Larvae Net.
- Shop, lapak jentik, skill, achievement, smartwatch, dan sistem penyakit fiktif.

## Struktur repo

| Folder | Isi |
|---|---|
| `Assets/BuzzKill/Scripts` | Kode C# game |
| `Assets/BuzzKill/Editor` | Setup proyek (URP, material, scene, build) |
| `Assets/BuzzKill/Resources` | Model FBX, ikon, dan `Balance.asset` |
| `Blender/` | Berkas pembuat aset 3D |
| `Build/` dan `BuzzKill-Windows.zip` | Hasil build Windows |
| `docs/` | Dokumentasi, laporan, dan screenshot |

## Dokumentasi

- [Dokumentasi teknis](docs/DOKUMENTASI.md)
- [Laporan (PDF)](docs/Laporan_BuzzKill.pdf) dan [Laporan (Word)](docs/Laporan_BuzzKill.docx)
- Screenshot: [`docs/screenshots/`](docs/screenshots)

## Tim

[Nama Anggota 1] · [Nama Anggota 2] · [Nama Anggota 3]
