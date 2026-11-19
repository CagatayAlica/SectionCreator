# CufsmSharp

[![CI](https://github.com/BizimGri/CufsmSharp/actions/workflows/ci.yml/badge.svg)](https://github.com/BizimGri/CufsmSharp/actions/workflows/ci.yml)
[![Lisans: MIT](https://img.shields.io/badge/Lisans-MIT-yellow.svg)](LICENSE)

[`EurocodeFunctions_V05/V02/Main.py`](https://github.com/CagatayAlica/EurocodeFunctions_V05) içindeki elastik sonlu şerit imza-eğrisi akışının bağımsız C# uygulamasıdır. Eski Python örneğindeki kıvrımlı C kesitini eksenel basınç ve güçlü eksen bükülmesi altında çözer; çalışma anında Python, MATLAB, pyCUFSM veya kaynak depolara ihtiyaç duymaz.

English documentation: [README.md](README.md).

> [!IMPORTANT]
> Bu proje CUFSM veya EurocodeFunctions'ın tamamının portu değildir; doğrulanmış, sınırlı bir tarihsel yürütme yolunu kapsar. Sonuçlar elastik burkulma sonuçlarıdır ve tasarım amacıyla kullanılmadan önce bağımsız mühendislik kontrolü gerektirir.

## Amaç ve kaynak ilişkisi

Eski Python projesi, [pyCUFSM](https://github.com/brookshsmith/pyCUFSM) kodunun tarihsel bir kopyasını kendi içine alır. pyCUFSM de MATLAB tabanlı [CUFSM](https://github.com/thinwalled/cufsm-git) projesinin Python portudur. CufsmSharp, eski `Main.py` hesabını dağıtılabilir ve yönetilen bir C# kod tabanında korur; ayrıca sonuçların ilan edilen tolerans içinde eşdeğer kaldığını makine tarafından okunabilir dosyalarla kanıtlar.

Varsayılan çalıştırma şunları üretir:

- S350 malzeme (`fy = 350 MPa`, `fu = 420 MPa`),
- 140 × 45 × 10 × 1.2 mm, iç yarıçapı 2.5 mm olan kıvrımlı C kesiti,
- eksenel basınç ve güçlü eksen bükülmesi imza eğrileri,
- 74 yarım dalga boyunun her birinde ilk 10 pozitif özdeğer,
- JSON, CSV, SVG ve metin çıktıları.

## Hızlı kullanım

[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) kurulu olmalıdır:

```bash
dotnet run --project src/Cufsm.Cli/Cufsm.Cli.csproj -c Release -- \
  --output artifacts/csharp
```

Kesit parametrelerini değiştirme örneği:

```bash
dotnet run --project src/Cufsm.Cli/Cufsm.Cli.csproj -c Release -- \
  --web 140 --flange 45 --lip 10 --thickness 1.2 --radius 2.5 \
  --rotation 270 --fy 350 --fu 420 --output artifacts/custom
```

Tüm seçenekler için `--help` kullanılabilir. Üretilen temel dosyalar:

- `csharp_results.json`: tüm sayısal sonuçlar ve ilk 10 mod,
- `csharp_axial.csv`, `csharp_bending.csv`: imza eğrileri,
- `csharp_axial.svg`, `csharp_bending.svg`: bağımsız C# grafikleri,
- `summary.txt`: kritik mod özeti.

Hazır bağımsız uygulamalar [GitHub Releases](https://github.com/BizimGri/CufsmSharp/releases) sayfasındadır. macOS Apple Silicon için yerel paket üretmek üzere:

```bash
./scripts/publish.sh
./publish/osx-arm64/Cufsm.Cli --output ./standalone-results
```

## Doğrulama

Nihai referans, MATLAB R2025b ile derlenmiş resmi Apple Silicon CUFSM v5.66 uygulamasıdır. Uygulama MATLAB Runtime R2025b Update 1 ile çalıştırıldı; resmi derlenmiş bileşendeki gerçek `stripmain` fonksiyonu, GUI’ye ihtiyaç duymadan tarihsel girdilerle doğrudan çağrıldı.

CUFSM v5.66 etiketi ile güncel `main` (`d16e281`, kaynak sürümü 5.75) aynı `analysis/` Git ağacına sahiptir: `e7f1a1c5e526799ec21ee61caaef3f9989f2ed56`. Aralarında değişmiş hiçbir sayısal analiz dosyası yoktur. Bu nedenle derlenmiş v5.66 sonucu, bu klasik imza-eğrisi yolu için güncel MATLAB analiz çekirdeğini de doğrular. v5.66 sonrasındaki GUI ve yardımcı dosyaların aynı olduğu iddia edilmez.

| Durum | Karşılaştırma | İmza eğrisi en büyük bağıl fark | İlk 10 mod en büyük bağıl fark | Sonuç |
|---|---|---:|---:|:---:|
| Eksenel | Tarihsel Python – MATLAB | %0.001492 | %0.001492 | PASS |
| Eksenel | CufsmSharp – MATLAB | %0.002694 | %0.002694 | PASS |
| Bükülme | Tarihsel Python – MATLAB | %0.002312 | %0.002402 | PASS |
| Bükülme | CufsmSharp – MATLAB | %0.001836 | %0.002627 | PASS |

Toplam 2.960 ikili özdeğer kontrolünün tamamı (74 boy × 10 mod × 2 yükleme × 2 uygulama) %0.01 toleransını geçti. Dört tarihsel yerel/distorsiyonel minimumun yarım dalga boyları MATLAB, Python ve C#’ta aynıdır. MATLAB, SciPy ve Math.NET farklı genelleştirilmiş özdeğer yolları kullandığı için bit düzeyinde eşitlik beklenmez.

![Eksenel MATLAB, Python ve C# karşılaştırması](artifacts/matlab-comparison/matlab_comparison_axial.png)

![Bükülme MATLAB, Python ve C# karşılaştırması](artifacts/matlab-comparison/matlab_comparison_bending.png)

Referans politikası açıktır: C# uygulamasında sonlu şerit denklemleri için MATLAB CUFSM `analysis/` kodu esas alındı; korunacak geometri, gerilmeler, uzunluk dizisi, parametreler ve tarihsel davranış için eski Python uygulaması kullanıldı. Resmi derlenmiş MATLAB bileşeni bağımsız nihai doğrulama kaynağıdır.

Önemli bir girdi ayrıntısı vardır: uygulamanın `Material` nesnesinde `E = 210.000 MPa` bulunurken `BucklingAnalysis.py`, sonlu şerit çözüm satırında ayrıca `E = 29.500 ksi` ve `ν = 0.3` değerlerini sabitler. CufsmSharp kasıtlı olarak bu çözüm sabitlerini kullanır ve JSON çıktısına yazar.

Kaydedilmiş referansa karşı C# regresyon testi:

```bash
dotnet run --project tests/Cufsm.Tests/Cufsm.Tests.csproj -c Release -- \
  artifacts/reference/python_reference.json \
  artifacts/matlab/matlab_compiled_reference.json
```

Üç kaynak deponun kardeş klasörlerde olduğu tam doğrulama zinciri:

```bash
./scripts/validate.sh
```

Tam inceleme için [ayrıntılı Türkçe rapora](docs/REPORT_TR.md), [MATLAB doğrulama ayrıntılarına](docs/MATLAB_VALIDATION.md) ve İngilizce [Validation](docs/VALIDATION.md) belgesine bakın. Makine-okunur sonuçlar ile grafikler [`artifacts/matlab/`](artifacts/matlab/) ve [`artifacts/matlab-comparison/`](artifacts/matlab-comparison/) altındadır.

## Kapsam ve sınırlar

Taşınan kapsam; kıvrımlı C kesiti, S–S mesnet, tek boyuna terim (`m = 1`), elastik imza eğrileri, eksenel basınç ve eski `Main.py` tarafından kullanılan güçlü eksen bükülmesidir.

Henüz kapsanmayanlar: Eurocode etkin kesit/direnç hesapları, U/Omega kesit üreticileri, yaylar, kullanıcı kısıtları, genel sınır koşulları, cFSM modal tabanları ve mod şekli görselleştirmesidir.

## Lisanslar

CufsmSharp [MIT Lisansı](LICENSE) ile yayımlanır. CUFSM ve Math.NET lisans metinleri ile pyCUFSM'nin yalnızca doğrulamadaki rolü [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) dosyasında açıklanmıştır.
