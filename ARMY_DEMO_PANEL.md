# Ordu / Nüfus ve Demo Kontrolleri

## Kullanım

- Unity Editor: `RTS > Demo > Enable Test Controls` seçeneğini açın, MainWorld sahnesinde Play ve Host başlatın. Host ekranındaki **DEMO** düğmesi paneli açar. Bu seçenek Editor oturumuna özeldir ve varsayılanı kapalıdır. Çalışırken de açılıp kapatılabilir.
- Demo EXE: Build Profiles içinden **Development Build** işaretleyerek Windows build alın. `AgeOfEmpires.exe -rts-demo` ile başlatın. Ardından Host olun. Hem Development Build hem başlatma parametresi gerekir.
- Normal release build parametre verilse bile demo komutlarını kabul etmez. Client, geliştirme modunda da paneli kullanamaz.
- Hedef düğmesi bağlı oyuncular arasında sırayla geçer. Player 1/2 etiketi aktif oyuncuların PlayerId sırasıdır; Host etiketi yerel Host'u belirtir. Ayrılan oyuncu hedef olarak kabul edilmez.
- Set mevcut dört bakiyeyi girilen değerlere ayarlar; Add dört değeri mevcut bakiyeye ekler. Spawn alanları mevcut toplamı değiştirmez, belirtilen sayıda **ek** birim oluşturur.
- Spawn işlemi başına toplam 1–50 birim; kapasite en az kullanılan/rezerve nüfus, en fazla 10000 olabilir. Kaynaklar negatif olamaz, int üst sınırını aşamaz. Taşma tüm kaynak işlemini reddeder.
- Kaynak ve ordu panelleri sağda, birbirinden bağımsız açılıp kapanır. Demo paneli soldadır ve başlangıçta kapalıdır. Sayısal alan düzenlenirken kamera, birim ve bina klavye komutları durdurulur; mevcut pointer/UI kontrolleri dünya tıklamalarını engeller.
- Inspector'da yeni bağlantı kurmanız gerekmez. Mevcut RTSPlayerHUD, FusionSessionLauncher ve NetworkMatchSpawner referansları kullanılır. Yeni paket gerekmez.

## Dosyalar ve uygulama

Yeni dosyalar (Unity `.meta` dosyalarıyla birlikte):

- `Assets/Scripts/Units/UnitRoster.cs`: yaşayan birim sayımı ve dört türün kimliği.
- `Assets/Scripts/Networking/DemoMode.cs`: Editor/development, oturum ve Host kapıları.
- `Assets/Scripts/Networking/DemoSessionControls.cs`: Host'a yerel test işlemleri ve sınırlı spawn kuyruğu.
- `Assets/Scripts/UI/RTSDemoPanel.cs`: hedef seçimi, sayısal girişler, işlemler ve durum mesajları.
- `Assets/Editor/DemoControlsMenu.cs`: Editor oturumu için test modu menüsü.
- `Assets/Editor/ArmyDemoValidation.cs`: tekrar çalıştırılabilen yerel Play Mode doğrulaması.

Değiştirilen dosyalar:

- `Assets/Scripts/UI/RTSPlayerHUD.cs`: bağımsız ordu paneli, birim ikonları, kaynak/ordu yerleşimi, demo panelinin oluşturulması.
- `Assets/Scripts/Units/UnitSelection.cs`: etkin birim kayıt kümesi ve önbelleklenmiş NetworkObject erişimi.
- `Assets/Scripts/Resources/ResourceWallet.cs`: toplu, doğrulanan Set/Add işlemleri. Add işlemi herhangi bir kaynak taşarsa hiçbir bakiyeyi değiştirmez.
- `Assets/Scripts/Networking/NetworkPlayerEconomy.cs`: kontrollü demo kaynak/kapasite API'leri ve nüfus başlangıç durumu erişimi.
- `Assets/Scripts/Networking/NetworkMatchSpawner.cs`: mevcut dört prefab referansına salt okunur erişim; mevcut başlangıç yerleştirme algoritmasını ortak yardımcıya yönlendirme.
- `Assets/Scripts/Networking/NetworkSpawnPosition.cs`: normal başlangıç üretimi ile demo üretiminin paylaştığı NavMesh/mesafe/engel kontrolü.
- `Assets/Scripts/Base/BaseFenceController.cs`: mevcut üretilmiş çitlerin sınırlarını salt okunur toplama.
- `Assets/Scripts/Camera/RTSCameraController.cs`, `Assets/Scripts/Commands/RTSUnitCommandController.cs`, `Assets/Scripts/BuildingS/RTSBuildingController.cs`: metin alanı odaktayken oyun klavye komutlarını engelleme.

Çıktılar: `ARMY_DEMO_VALIDATION.txt`, `ARMY_DEMO_PREVIEW.png`, bu rapor.

### Birimler nasıl sayılıyor?

UnitSelection etkin kayıt kümesi 0,2 saniyede bir okunur; her kare sahne taraması yapılmaz. Aynı Runner'a bağlı, geçerli NetworkObject sahibi, InputAuthority'si yerel oyuncu olan, sağlık değeri pozitif birimler sayılır. Tür UnitData.unitName üzerinden belirlenir. Üretim kuyruğu ve fog görünürlüğü sayımı etkilemez. Nüfus alt satırı doğrudan yerel NetworkPlayerEconomy.Population / PopulationCapacity değerlerini gösterir; rezerve nüfus ile yaşayan tür toplamının geçici farkı korunur.

### Gerçek kaynak, spawn ve kapasite

Kaynak işlemleri NetworkPlayerEconomy'nin otorite kontrollü API'sinden mevcut ResourceWallet'a gider; ardından mevcut network bakiyeleri senkronize edilir. İkinci bir bakiye oluşturulmadı. Üretim ve yükseltmeler aynı wallet'ı harcar.

Spawn, NetworkMatchSpawner'daki gerçek Worker/Builder/Soldier/Archer NetworkObject prefablarını kullanır. Mevcut yerleştirme algoritması ortak NetworkSpawnPosition yardımcısına çıkarılmıştır. NavMesh örnekleme, 35 metre üs yakınlığı, 2,5 metre birim aralığı, fiziksel engeller, bina sınırları ve görsel çit sınırları denetlenir. Host Runner.Spawn çağrısına hedef oyuncunun InputAuthority'si verilir. Kaynak harcanmaz; normal üretim kuyruğu değiştirilmez. Her spawn öncesi normal nüfus rezervasyonu yapılır; başarısız spawn rezervasyonu iade eder. Sonraki ölüm mevcut nüfus azaltma yolunu kullanır. Kare başına en fazla iki spawn denemesi yapılır. Uygun alan bulunamazsa kısmi sonuç açıkça raporlanır.

Kapasite, aynı NetworkPlayerEconomy.PopulationCapacity değerini değiştirir. Yaşayan/rezerve Population altına düşemez. House artışı aynı değere normal şekilde eklenmeye devam eder. Tüm değişiklikler oturum içindir; başlangıç prefab değerleri değişmez.

### Güvenlik

Demo paneli ve backend yalnız etkin demo modundaki, çalışan server/Host Runner için kullanılabilir. Ekonomi API'leri ayrıca StateAuthority ve demo kapısını denetler. Client'tan Host'a demo RPC'si eklenmedi; Client'ın test komutu gönderme yolu yoktur. Normal oyuncu komutları değişmedi. Artan istek kimliği tekrarları, 0,35 saniye bekleme hızlı tıklamaları, busy durumu eşzamanlı spawn'ları engeller. Hedef aktif oyuncu ve gerçek ekonomiyle doğrulanır. Girişler negatif, taşan veya aşırı miktarlarda reddedilir.

## Gerçek doğrulama sonuçları

18 Kasım 2026, Unity 6000.6.0f1 / Fusion 2.1.4:

- Runtime C#, Editor C# ve UNITY_EDITOR/DEVELOPMENT_BUILD tanımları çıkarılmış normal release C# derlemeleri başarılı.
- Unity kendi Assembly-CSharp ve Editor derlemesini tamamladı. Editor.log içindeki Fusion.CodeGen.ILWeaverBindings aşaması başarılı. Yeni network prefab/alan/RPC eklenmedi; mevcut prefablar gerçek Fusion spawn'larında kullanıldı.
- MainWorld üzerinde Fusion **Single** ile yerel Play Mode testi: **49 PASS**, hata yok. Ayrıntılı tek tek sonuçlar `ARMY_DEMO_VALIDATION.txt` içinde.
- Başlangıç 3/2/1/1; yabancı sahip dışlama; fog ile gizlenmiş kendi birimi sayımı; bağımsız panel toggle ve panel çakışmaması geçti.
- Set 5000, Add, HUD/wallet eşitliği, taşmanın atomik reddi, tekrar istek ve hızlı tıklama reddi geçti.
- Kapasite 50, +10 Soldier → 11 Soldier / 17 nüfus, ücretsiz gerçek spawn, NavMesh ve ayrı pozisyonlar geçti. Ayrı sahipli ekonomi değişmedi.
- Soldier ölümü, normal Barracks kuyruğunda rezervasyon/sayım ayrımı, tamamlanan üretim, House +5 ve gerçek wallet ile Stronghold yükseltmesi geçti.
- Normal modda demo kaynak, kapasite ve spawn girişlerinin reddi geçti.
- 1920x1080 ekran görüntüsü incelendi; üç panel okunaklı ve çakışmıyor. CanvasScaler mevcut ekran boyutuna ölçekler. Diğer çözünürlükler görsel olarak ayrıca test edilmedi.
- Ekonomi prefabının SHA256 değeri görev öncesiyle aynı. Projede mevcut dört başlangıç bakiyesi 2000 olarak bırakıldı; prompttaki örnek başlangıç değerlerine zorlanmadı.

Sınırlar: Bu Single test iki bilgisayarlı Host/Client testi değildir. Gerçek Client yetkisizlik denemesi, bağlı Player 2'nin Host seçicisinden değiştirilmesi, iki ekranda replikasyon, canlı savaş ve fiilen devriyeye atanmış askerlerin davranışı bu görevde canlı oturumda doğrulanmadı. EXE build/çalıştırma yapılmadı. Release güvenliği derleme koşullarıyla kontrol edildi.

Devriye alt sayacı bilerek gösterilmez: StrongholdPatrolController'ın gerçek görev listesi Host'ta tutulur, Client'a replike edilmez. Tahmini bilgi verilmedi. Var olan devriye mantığı değiştirilmedi. Test mevcut eşik fonksiyonunun 11 yaşayan Soldier için kota ürettiğini doğrular; fiili devriye ataması/savaşı için aşağıdaki canlı kontrol gerekir.

## Sunum öncesi iki oyunculu kontrol

1. Editor'da demo modunu açın veya Development Build'i `-rts-demo` ile başlatın. Host ve Client bağlayın. İkisinde de yalnız kendi 3 Worker, 2 Builder, 1 Soldier, 1 Archer sayıldığını kontrol edin.
2. Host DEMO panelinde Player 1'i seçsin, dört kaynağı Set 5000 yapsın. Player 1 HUD'ı değişmeli, Player 2 değişmemeli. Add 1000 için 6000 sonucunu deneyin.
3. Kapasite 50, Soldier 10, diğer türler 0 ile Spawn yapın: 11 Soldier, 17/50 nüfus; gerçek 10 yeni prefab iki ekranda görünmeli, fog düşman görünürlüğünü korumalı.
4. Asker seçimi/hareket/saldırı ve gerçek devriyeye atamayı izleyin; devriyedeki asker düşmanla savaşabilmeli. Bir Soldier öldürün: sayı ve nüfus bir azalmalı.
5. Player 2'yi hedefleyip kaynak/kapasite/spawn işlemlerini tekrarlayın; Player 1 değişmemeli. Client yalnız kendi ordu ve nüfusunu görmeli.
6. Normal Town Center/Barracks üretimi, Stronghold yükseltmesi ve House tamamlanmasını deneyin. Kuyruk nüfusu rezervasyon yapmalı, ordu sayısı tamamlanınca artmalı.
7. Negatif/taşan giriş, 51 birim, yetersiz kapasite, hızlı çift tıklama ve oyuncunun ayrılması durumlarını deneyin. Sonuç mesajı açıklayıcı olmalı.
8. Client'ta demo flag açık olsa da panel/komut erişimi olmamalı. Editor demo kapalıyken ve normal release EXE'de `-rts-demo` verilse de test komutları kapalı kalmalı.

AI Agent, MCP, Ollama ve RAG entegrasyonuna başlanmadı. Otomatik Git commit/push yapılmadı.
