# BuzzKill: The Ultimate Mosquito Hunter

Game first-person bergaya blocky, dikontrol mouse dan keyboard. Unity 2022.3.62f1 (URP), model dibuat di Blender 5.0.

## Tahap pengerjaan

| Tahap | Isi | Screenshot |
|---|---|---|
| 1. Pemodelan | 52 model dibuat di Blender: serangga, tangan, senjata, perabot | `screenshots/01-blender/` |
| 2. Workspace Blender | File `Blender/buzzkill_assets.blend` dibuka di Blender | `screenshots/03-blender-ui/` |
| 3. Import ke Unity | Export FBX ke `Assets/BuzzKill/Resources/Models/` | |
| 4. Gameplay | Combat, AI serangga, ekonomi, skill, penyakit, misi, achievement, save | `screenshots/02-game/` (nama file: stage1-*, anomaly-*, weapon-*, larvae-*) |
| 5. Level | Satu rumah besar: 4 ruangan, halaman belakang, taman | `screenshots/02-game/` (stage*-overview, stage*-side, house-*, market-outside) |
| 6. UI | Menu utama, settings, shop, smartwatch | `screenshots/02-game/` (menu-*, shop, watch-*, pause-menu) |
| 7. Pengujian | Tes otomatis dengan hasil PASS/FAIL | `screenshots/02-game/test-report.txt` |

Model dibuat lewat skrip Python Blender (`Blender/make_assets.py`). Level dan UI disusun oleh kode C# saat game berjalan, jadi scene `BuzzKill.unity` memang kosong sebelum Play.

## Shop

Shop dan lapak jentik ada di halaman depan. Keluar lewat pintu depan (ruang tamu) atau pintu samping (kamar tidur). Dari halaman belakang ada jalan samping.

## Nyamuk anomali

Model termasuk 4 anomali. Muncul acak mulai stage 2, maksimal satu sekaligus.

| Nama | Keistimewaan |
|---|---|
| Ghost Mosquito | Berkala jadi tak terlihat; kena pukul jadi terlihat |
| Golden Mosquito | Tidak menggigit, sangat lincah, hadiah 150 G, kabur setelah 25 detik |
| Bloated Mosquito | Meledak saat mati: melukai serangga sekitar dan pemain yang dekat |
| Glitch Mosquito | Gerak tersentak, pecah jadi dua saat mati |

## Perbaikan bentuk, animasi, dan UI

| Bagian | Perubahan | Screenshot |
|---|---|---|
| Serangga | Badan bulat bersegmen, sayap lonjong berurat, kaki meruncing bersendi, antena berbulu | `01-blender/` |
| Tangan | Jari beruas, ibu jari, pergelangan, manset | `01-blender/Arm Right.png` |
| Perabot dan alam | Perabot diberi detail (panel, gagang, kaki runcing, bantal, gorden); pohon, semak, sarang jadi gumpalan bulat | `01-blender/` |
| UI | Panel krem berheader hijau, tombol timbul, kartu stage bernomor, ikon equipment, tombol keyboard di briefing | `02-game/` |

Dua bug yang ditemukan dan diperbaiki:

1. Sayap tidak bergerak. Blender menamai part ganda `WingL.001` dan seterusnya, jadi game hanya menemukan sayap model pertama.
2. Sayap berada di bawah badan. Export FBX dengan `bake_space_transform` menggeser part anak; opsi itu sekarang hanya dipakai untuk model tanpa part anak.

Tes otomatis mengecek bahwa semua jenis serangga punya sayap di atas badan yang bergerak.

## Tangan dan tombol menu

- Tangan dibuat ulang sebagai satu bentuk mulus. Ada tangan terbuka, genggaman gagang (swatter, raket, jaring), dan genggaman botol semprot.
- Arah kiri dan kanan diperbaiki: export FBX mencerminkan sumbu X, jadi ibu jari sebelumnya menghadap ke luar.
- Tombol menu berbentuk lonjong dengan ikon 3D (`Resources/Icons/Ui_*.png`).

## Cara membagikan

Kirim `BuzzKill-Windows.zip`. Penerima mengekstrak semuanya, lalu menjalankan `BuzzKill.exe`. Hanya untuk Windows 64-bit.

## Kontrol

| Tombol | Fungsi |
|---|---|
| WASD, Shift, Space | Jalan, lari, lompat |
| Klik kiri / kanan | Tepuk atau ayun |
| Klik kiri + kanan, atau F | Clap |
| Gerakkan mouse cepat saat klik | Critical hit |
| 1 2 3 4 5 | Tangan, swatter, raket, semprotan, jaring jentik |
| G, R | Simpan senjata, isi ulang |
| E | Interaksi (pintu, shop, jual jentik) |
| Q, V | Obat, vitamin |
| Tab | Smartwatch |
| Esc | Pause |

## Menjalankan

- Main: jalankan `Build/BuzzKill.exe`.
- Edit: buka folder ini di Unity Hub, buka `Assets/BuzzKill/Scenes/BuzzKill.unity`, tekan Play.
- Build ulang: `bash build.sh`. Build ulang plus tes: `bash build.sh test`.
- Angka balance (damage, harga, misi): `Assets/BuzzKill/Resources/Balance.asset`.
- Save: `%USERPROFILE%\AppData\LocalLow\BuzzKillTeam\BuzzKill\save.json`.

## Beda dari brief awal

- Bukan VR. Tidak ada OpenXR, XR Toolkit, snap turn, teleport, atau haptic.
- Unity 2022.3, bukan Unity 6.
- Input memakai Input Manager lama, bukan paket Input System.
- Satu scene, bukan satu scene per stage.
- Efek penyakit berupa goyangan kamera, kabut warna, dan suara batuk. Tidak ada blur asli.
- Tidak ada baked lighting, reflection probe, occlusion culling, atau LOD.
- Suara disintesis lewat kode, sederhana.
- Tidak ada upgrade senjata; yang ada isi ulang dan skill.
- Mekanisme penyakit adalah fiksi game, bukan informasi medis.

## Belum diuji

Tes otomatis memanggil fungsi game langsung. Rasa kontrol mouse, ambang critical hit, tingkat kesulitan, suara, dan jalan lewat pintu belum dimainkan manusia.
