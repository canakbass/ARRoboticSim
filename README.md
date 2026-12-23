# ARRoboticSim

Stäubli TX90 altı eksenli robot kolunu artırılmış gerçeklikte masaya ya da zemine yerleştirip telefondan hareket ettirmeye yarayan bir Unity uygulaması. Kinematik ve yörünge hesabı uygulamanın içinde, C# ile yapılır; çalışması için sunucu gerekmez.

## Ne yapar?

- **Yerleştirme:** Unity'nin Mobile AR şablonundaki nesne menüsünden robot seçilir ve algılanan düzleme konur. Robot seçiliyken "Robot Kontrol" düğmesi görünür.
- **İleri kinematik:** Altı eklem kaydırıcıyla sürülür, uç noktanın konumu mm olarak gösterilir.
- **Ters kinematik:** Girilen X/Y/Z hedefi, sönümlü en küçük kareler yöntemiyle sayısal olarak çözülür. Hedef yönelim sabittir (RPY = 0).
- **Görev yöneticisi:** Git, Bekle, Tut ve Bırak adımlarından bir sıra kurulup çalıştırılır. Adımlar kopyalanabilir, silinebilir, sürüklenerek sıralanabilir.
- **Çalışma uzayı:** İlk üç eklem taranır, ulaşılabilen noktalar parçacık bulutu olarak çizilir. Engel arkasında kalan noktalar elenir.
- **Yörünge ve tork:** Hareketler beşinci derece polinomla yumuşatılır. Hareket sonunda uçtaki yükün gerektirdiği statik tork konsola yazılır.

## Gereksinimler

- Unity **6000.3.8f1** (Android ya da iOS derleme desteğiyle)
- [Git LFS](https://git-lfs.com): model, görsel ve font dosyaları LFS'te durur
- ARCore destekli Android telefon (en az API 30) ya da ARKit destekli iOS cihaz

Paketler (AR Foundation, XR Interaction Toolkit, URDF Importer vb.) `Packages/manifest.json` içindedir; Unity ilk açılışta indirir. URDF Importer GitHub'dan geldiği için bilgisayarda `git` kurulu olmalıdır.

## Çalıştırma

```bash
git lfs install
git clone https://github.com/canakbass/ARRoboticSim.git
```

1. Klasörü Unity Hub ile açın.
2. `Assets/Scenes/SampleScene.unity` sahnesini yükleyin.
3. **File > Build Profiles** ekranından Android ya da iOS'u seçip cihaza derleyin.

## Klasör yapısı

| Yol | İçerik |
| --- | --- |
| `Assets/Scripts/*.cs` | Projenin kendi kodu |
| `Assets/Scripts/*.py` | İsteğe bağlı FastAPI sunucusu |
| `Assets/Prefabs/` | Robotun AR'a hazır prefab'ları |
| `Assets/staubli_tx90_support/` | TX90, TX90L ve TX90XL URDF ve ağ dosyaları |
| `Assets/MobileARTemplateAssets/`, `Assets/Samples/`, `Assets/TextMesh Pro/` | Unity şablonu ve paket örnekleri |

Başlıca betikler:

- `KinematicsEngine.cs`: ileri ve ters kinematik, Jacobian, statik tork
- `TrajectoryPlanner.cs`: beşinci derece yörünge
- `RobotController.cs`: eklem motorları, görev sırası, acil durdurma, tutma ve bırakma
- `RobotUIManager.cs`: kontrol paneli (arayüz kodla kurulur)
- `RobotSelectBridge.cs`: şablonun seçim menüsü ile kontrol paneli arasındaki bağlantı

## İsteğe bağlı Python sunucusu

Aynı hesapların ilk sürümü FastAPI ile yazılmıştı. Uygulama artık bunu kullanmıyor; `ApiManager.cs` de sahneye bağlı değil. Hesapları ayrıca denemek için:

```bash
cd Assets/Scripts
pip install -r requirements.txt
uvicorn app:app --reload
```

Uç noktalar `http://localhost:8000/docs` adresinde listelenir.

## Sınırlar

- Ters kinematik eklem sınırlarını denetlemez. "Çözüm Bulundu" yazsa da robot, sınır dışındaki bir açıya gidemez.
- Çarpışmada otomatik durma yoktur; `RobotCollisionDetector.cs` boş bırakılmıştır. Hareket yalnız STOP düğmesiyle durur.
- `ARPlaneSolidifier.cs` devrede değildir: sahneye eklenmemiştir ve beklediği `UNITY_XR_ARFOUNDATION` simgesi projede tanımlı değildir.
- "Tut" adımı gerçek bir tutucu modeli değildir; son ekleme 50 cm'den yakın en yakın nesneyi kola bağlar.
- Tork hesabı yalnız uçtaki yükü içerir, kolun kendi ağırlığını ve hareketin dinamiğini içermez.
- Bu bir görselleştirme projesidir, gerçek robotu sürmez.

## Kaynaklar

Robot modeli [ros-industrial/staubli_experimental](https://github.com/ros-industrial/staubli_experimental) deposundan alınmıştır. Stäubli ve TX90 adları sahibine aittir; bu projenin üreticiyle bağlantısı yoktur.
