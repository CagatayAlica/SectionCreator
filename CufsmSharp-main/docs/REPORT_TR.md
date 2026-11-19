# EurocodeFunctions_V05 → C# dönüşüm ve doğrulama raporu

Tarih: 26 Ağustos 2026

## Sonuç

Kaynak ilişkisi doğrulandı ve `EurocodeFunctions_V05/V02` dalındaki mevcut `Main.py` yürütme yolu bağımsız bir C# uygulamasına taşındı.

- Eski proje gerçekten kendi içine kopyalanmış pyCUFSM kodunu çağırıyor.
- pyCUFSM, kendi README’sinde MATLAB CUFSM’nin Python portu olduğunu açıkça belirtiyor.
- C# uygulaması Python, MATLAB, pyCUFSM veya üç kaynak depodan hiçbirini çalışma anında çağırmıyor.
- Resmi MATLAB R2025b ile derlenmiş CUFSM v5.66 bileşenindeki gerçek `stripmain` fonksiyonu ayrıca çalıştırıldı.
- v5.66 ile güncel CUFSM `main` (kaynak sürümü 5.75) aynı `analysis/` Git ağacına sahiptir; aralarında değişmiş sayısal analiz dosyası yoktur.
- MATLAB–Python–C# zincirinde 74 boy × 10 mod × 2 yükleme × 2 ikili karşılaştırma olmak üzere 2.960 özdeğer kontrol edildi.
- Test sonucu `PASS`; dört kritik modun dalga boyları üç uygulamada da aynıdır.

Bit düzeyinde aynı kayan nokta sayıları beklenmedi. C#–MATLAB karşılaştırmasında en büyük bağıl fark eksenelde **2.694×10⁻⁵**, bükülmede ilk 10 mod içinde **2.627×10⁻⁵** oldu. Ayrı Python–C# denetimindeki en büyük fark **5.029×10⁻⁵ = %0.005029** değerindedir. MATLAB, SciPy ve Math.NET farklı genelleştirilmiş özdeğer yolları kullanır; özellikle 300 inç civarında matrisler kötü koşullu hale gelir. Tüm farklar %0.01 toleransının altındadır ve kritik mod sınıflandırmasını veya dalga boyunu değiştirmez.

## 1. Kaynak ve bağımlılık zinciri

İncelenen kopyalar:

| Kaynak | Dal / commit |
|---|---|
| [CagatayAlica/EurocodeFunctions_V05](https://github.com/CagatayAlica/EurocodeFunctions_V05) | `V02`, `b045bdb` |
| [brookshsmith/pyCUFSM](https://github.com/brookshsmith/pyCUFSM) | `master`, `955fcc9` |
| [thinwalled/cufsm-git](https://github.com/thinwalled/cufsm-git) resmi derlenmiş sürüm | `v5.66`, `672e0e6` |
| [thinwalled/cufsm-git](https://github.com/thinwalled/cufsm-git) güncel kaynak | `main`, `d16e281` (5.75) |

Gerçek çağrı yolu:

```text
Main.py
  → FSA/Program/Runner.py
  → FSA/Program/Organizer.py
  → FSA/Program/BucklingAnalysis.py
  → FSA/pycufsm/fsm.py::strip
  → FSA/pycufsm/analysis_p.py
```

`BucklingAnalysis.py`, `strip` ve `stress_gen` fonksiyonlarını doğrudan `FSA.pycufsm` paketinden içe aktarıyor. Gömülü `_version.py` kendisini `0.1.3` olarak tanımlıyor; ancak bu klasör temiz bir pyCUFSM `v0.1.3` etiketi değil. Paket öneki normalleştirildiğinde 11 gömülü modülün her biri pyCUFSM geçmişindeki gerçek commitlerle birebir eşleşiyor; eşleşmeler 2023–2024 tarihleri arasında ve bazıları `v0.1.3` sonrasına ait. Dolayısıyla doğru tanım, “yerel içe-aktarım adları değiştirilmiş, sürüm dosyası güncellenmemiş pyCUFSM tarihsel anlık görüntüsü”dür.

Python–MATLAB karşılığı da hem kaynak yorumları hem fonksiyon yapısı üzerinden doğrulandı:

| Python | MATLAB CUFSM |
|---|---|
| `fsm.strip` | `analysis/stripmain.m` |
| `analysis_p.k_kg_local` | `analysis/klocal.m` + `analysis/kglocal.m` |
| `analysis_p.trans` | `analysis/trans.m` |
| `analysis_p.assemble` | `analysis/assemble.m` |
| `analysis_p.elem_prop` | `analysis/elemprop.m` |
| `preprocess.stress_gen` | `analysis/stresgen.m` |
| `analysis_p.bc_i1_5` | `analysis/BC_I1_5.m` |

Makine tarafından üretilen köken kanıtı `artifacts/comparison/provenance_check.json` dosyasındadır.

### 1.1 MATLAB v5.66 ile güncel çekirdek aynı mı?

Sayısal çekirdek açısından evet. Aşağıdaki Git ağacı hem `v5.66:analysis` hem `HEAD:analysis` için aynıdır:

```text
e7f1a1c5e526799ec21ee61caaef3f9989f2ed56
```

`git diff v5.66..HEAD -- analysis` boş sonuç verir ve `stripmain.m` kaynak blobu da aynıdır. v5.66 sonrasındaki değişiklikler arayüz, şablon, yardımcı ve çizim dosyalarındadır. Bu nedenle resmi v5.66 derlemesinden alınan `stripmain` sonuçları, bu projede kullanılan klasik doğrudan girdiler için güncel sayısal çekirdeği de doğrular. GUI’nin veya bütün uygulamanın 5.75 ile aynı olduğu iddia edilmez; şifreli derleme içeriği için kaynak-kod hash eşitliği iddiasında da bulunulmaz.

C# geliştirilirken denklem ve matris düzeni için MATLAB `analysis/` kaynakları esas alındı. Eski Python uygulaması ise korunacak gerçek kullanım sözleşmesini — geometri, gerilme, birim, boy dizisi, sınır koşulu, mod sayısı ve minimum seçimi — belirledi. Son aşamada resmi derlenmiş MATLAB bileşeni bağımsız doğrulama kaynağı oldu.

## 2. Python referansının yeniden üretilmesi

`Main.py` önce değiştirilmeden çalıştırıldı. Yeni NumPy 2.5.2 ile gömülü eski kod şu hatada durdu:

```text
TypeError: only 0-dimensional arrays can be converted to Python scalars
```

Sebep `analysis_p.py` içindeki eski `int(np_array.reshape(1))` kullanımının NumPy 2.x’te kaldırılmasıdır. Kaynak kodu yamamak yerine tarihsel davranışı korumak için izole ortam şu sürümlere sabitlendi:

- Python 3.12.13
- NumPy 1.26.4
- SciPy 1.11.4
- Matplotlib 3.8.4
- mplcursors 0.5.3

Bu ortamda özgün `Main.py` başarıyla çalıştı. Ardından `validation/export_python_reference.py`, aynı sınıfları ve aynı çözüm yolunu kullanarak tam eğrileri, ilk 10 modu, düğüm gerilmelerini, CSV/JSON verisini ve iki grafiği kaydetti.

## 3. Resmi derlenmiş MATLAB doğrulaması

Kullanılan paket, CUFSM GitHub sürüm sayfasındaki resmi Apple Silicon v5.66 standalone kurulumudur. Kurulum arşivinin SHA-256 özeti:

```text
3969034b4b56e2a4dc96934caf4acfea9432c49ace0c5969973f459f6afe6c22
```

Paket MATLAB R2025b/MCR 25.2.0 ile derlenmiştir. Çalıştırma ortamı MATLAB Runtime R2025b Update 1 (`25.2.0.3042426`) ve Amazon Corretto 11’dir. Bileşen manifesti Java gerektiğini (`need_java=1`) belirtir.

Bu makinede resmi GUI süreci başladı fakat macOS 26.6.2 altında kullanılabilir görünür ana pencere açmadı. Sorun sayısal bileşende değildi. `validation/matlab-runtime-host/` içindeki küçük açık kaynaklı C++ taşıyıcı:

1. resmi uygulamanın çıkarılmış bileşenini MATLAB Runtime C API ile başlatır,
2. şekil görünürlüğünü kapatır,
3. aynı `.mat` girdilerini paketlenmiş `stripmain` fonksiyonuna `mclFeval` ile verir,
4. gerçek `curve` ve `shapes` çıktılarını kaydeder.

Taşıyıcı sonlu şerit hesabını yeniden uygulamaz ve resmi bileşeni değiştirmez. macOS Cocoa çalışma döngüsü nedeniyle geçici bir `.app` olarak derlenip çalıştırılır. Bütün işlem şu komutla tekrar üretilebilir:

```bash
./scripts/run-matlab-runtime-validation-macos.sh
```

MATLAB Runtime yalnızca önceden derlenmiş uygulamayı çalıştırabilir; keyfi güncel `.m` dosyalarını çalıştıramaz. `analysis/` ağacı değişmiş olsaydı tam MATLAB veya MATLAB Online gerekirdi. Burada v5.66 ile güncel çekirdek aynı olduğundan MATLAB deneme lisansı kurmaya gerek kalmadı.

Ham `.mat` çıktıları Git’e eklenmez; bütün sayısal değerler normalize edilmiş JSON’a aktarılmıştır. Ham çıktı özetleri:

```text
f038ddca5805c62c4d09c01da32ed7b79f23a6b88347ff796966b9dc19d7b5ff  matlab_result_axial.mat
462f4fdb9f3a077eca35559c53e8516f80b58c96a7fcf715da461b3b693f8b43  matlab_result_bending.mat
```

## 4. C# uygulamasının kapsamı ve yapısı

Taşınan güncel `Main.py` davranışı:

- 47 düğümlü, dört kıvrımlı C-kesit geometrisi,
- brüt alan, ağırlık merkezi, atalet, burulma, çarpılma ve kayma merkezi özellikleri,
- saf eksenel basınç ve güçlü eksen bükülmesi için düğüm gerilmeleri,
- S–S sınır koşulu ve tek boyuna terim (`m=1`),
- 74 yarım dalga boyu,
- elastik ve geometrik rijitlik matrislerinin kurulması,
- her boyda ilk 10 pozitif özdeğer,
- yerel/distorsiyonel minimum bulma sezgisi,
- JSON, CSV ve bağımsız SVG grafik çıktıları.

Ana dosyalar:

| Dosya | Görev |
|---|---|
| `src/Cufsm.Core/CSectionFactory.cs` | Kesit geometrisi ve brüt özellikler |
| `src/Cufsm.Core/FiniteStripModelBuilder.cs` | Birim dönüşümü ve gerilme üretimi |
| `src/Cufsm.Core/FiniteStripSolver.cs` | CUFSM sonlu şerit matrisleri |
| `src/Cufsm.Core/GeneralizedEigenSolver.cs` | Dengelenmiş özdeğer çözümü |
| `src/Cufsm.Core/CurveFeatures.cs` | Minimum/maksimum seçimi |
| `src/Cufsm.Cli` | Parametreli çalıştırma, JSON/CSV/SVG üretimi |
| `tests/Cufsm.Tests` | Python ve resmi derlenmiş MATLAB referanslarına karşı regresyon testi |

Çalışma zamanı bağımlılığı yalnızca MIT lisanslı Math.NET Numerics 5.0.0’dır; tek dosyalı yayına gömülür. Sonlu şerit denklemleri MIT lisanslı MATLAB CUFSM kaynağından uygulanmıştır. LGPL-3.0 pyCUFSM yalnızca doğrulama referansı üretmek için kullanılır ve C# uygulamasına bağlanmaz.

## 5. Sayısal karşılaştırma

Girdi, özgün `Main.py` ile aynıdır:

- S350, `fy = 350 MPa`, `fu = 420 MPa`,
- C 140×45×10×1.2 mm,
- iç yarıçap 2.5 mm,
- 270° yönelim,
- CUFSM çözümünde özgün kodla aynı `E = 29,500 ksi`, `ν = 0.3`.

Buradaki elastisite modülü, eski uygulamanın genel `Material` nesnesindeki `210.000 MPa` değeri değildir. `BucklingAnalysis.py`, CUFSM malzeme satırını ayrıca ve açıkça `29.500 ksi` olarak sabitler. İlk MATLAB girdi denemesinde bu ayrım denetlenmiş ve üç uygulamanın da gerçek sonlu şerit girdisine eşit olması sağlanmıştır.

Python–C# kaynak/regresyon karşılaştırması:

| Kontrol | Adet | En büyük fark | Sonuç |
|---|---:|---:|:---:|
| Kesit koordinatı | 94 sayı | 2.842×10⁻¹⁴ mm | PASS |
| Kesit özelliği | 13 | 5.960×10⁻⁸ mutlak (Cw’de 2.32×10⁻¹⁶ bağıl) | PASS |
| Eksenel düğüm gerilmesi | 47 | 8.922×10⁻¹⁵ bağıl | PASS |
| Bükülme düğüm gerilmesi | 47 | 8.922×10⁻¹⁵ bağıl | PASS |
| Eksenel imza eğrisi | 74 | 3.377×10⁻⁵ bağıl (%0.003377) | PASS |
| Bükülme imza eğrisi | 74 | 4.147×10⁻⁵ bağıl (%0.004147) | PASS |
| Her boydaki ilk 10 mod | 1.480 | 5.029×10⁻⁵ bağıl (%0.005029) | PASS |
| Kritik mod adı ve dalga boyu | 4 | aynı ayrık nokta | PASS |

Resmi derlenmiş MATLAB çekirdeğine karşı sonuç:

| Yükleme | Karşılaştırma | İmza eğrisi en büyük bağıl fark | İlk 10 mod en büyük bağıl fark | Tarihsel minimumlar | Sonuç |
|---|---|---:|---:|:---:|:---:|
| Eksenel | Python – MATLAB | 1.492×10⁻⁵ | 1.492×10⁻⁵ | aynı | PASS |
| Eksenel | C# – MATLAB | 2.694×10⁻⁵ | 2.694×10⁻⁵ | aynı | PASS |
| Bükülme | Python – MATLAB | 2.312×10⁻⁵ | 2.402×10⁻⁵ | aynı | PASS |
| Bükülme | C# – MATLAB | 1.836×10⁻⁵ | 2.627×10⁻⁵ | aynı | PASS |

Kritik değerler:

| Yükleme | Mod | Dalga boyu | MATLAB faktör | Python faktör | C# faktör | C# kritik gerilme |
|---|---|---:|---:|---:|---:|---:|
| Eksenel | Yerel | 107.950 mm | 0.225352617136 | 0.225352617121 | 0.225352617135 | 78.873416 MPa |
| Eksenel | Distorsiyonel | 317.500 mm | 0.357701299000 | 0.357701298608 | 0.357701298523 | 125.195454 MPa |
| Bükülme | Yerel | 38.100 mm | 4.517565774722 | 4.517565774688 | 4.517565774728 | 1581.148021 MPa |
| Bükülme | Distorsiyonel | 355.600 mm | 1.313058053073 | 1.313058049828 | 1.313058054214 | 459.570319 MPa |

MATLAB, Python ve C# eğrilerinin üst üste bindirilmiş grafikleri `artifacts/matlab-comparison/matlab_comparison_axial.png` ve `matlab_comparison_bending.png` dosyalarındadır. Nokta bazlı üçlü farklar `matlab_curve_comparison.csv`, toplu ölçüler `matlab_comparison_summary.json` içindedir. Eski Python–C# ayrıntıları ayrıca `artifacts/comparison/` altında korunur.

## 6. Bağımsız çalışma kanıtı

`scripts/publish.sh`, macOS arm64 için kendinden bağımsız tek dosya üretir:

```text
publish/osx-arm64/Cufsm.Cli
```

Yayınlanan dosya geçici, boş bir klasöre kopyalanarak kaynak depoların dışında çalıştırılmış ve aynı dört kritik sonucu üretmiştir. Bu koşulda Python, MATLAB, pyCUFSM ve üç Git deposu erişilebilir çalışma girdisi değildir.

Doğrulanan çalıştırılabilir dosyanın SHA-256 özeti:

```text
b5afcb01d3ab99097e97a6ea688b964b2b9b9d7bb2fa5071c79e6db5b8a4aee6  Cufsm.Cli
dc6d17d0fdde38f634b8763a11b4a15ce973fe79e2e45733422d03117927cfdf  CufsmSharp-v1.1.0-osx-arm64.zip
```

ZIP paketi uygulamaya ek olarak İngilizce/Türkçe README dosyalarını, proje MIT lisansını, üçüncü taraf bildirimlerini ve CUFSM/Math.NET lisans metinlerini içerir.

## 7. Sınırlar

Bu teslim, V02 dalındaki güncel `Main.py` tarafından gerçekten yürütülen yolu taşır. Depoda bulunan ancak bu ana akışta çağrılmayan aşağıdaki özellikler henüz C# kapsamında değildir:

- Eurocode etkin kesit ve direnç raporları,
- U ve Omega kesit üreticileri,
- yaylar ve kullanıcı kısıtları,
- S–S dışındaki genel sınır koşulları,
- cFSM modal kısıtlama/sınıflandırma tabanları,
- mod şekli görselleştirmesi.

Sonuçlar elastik burkulma hesabıdır. Üretim tasarımında kullanılmadan önce bağımsız mühendislik kontrolü ve ilgili standarda göre tasarım doğrulaması yapılmalıdır.
