# Stronghold, Fog of War, çit ve devriye raporu

Dört paket uygulandı. Yerel Unity/Fusion testleri ile iki makinedeki gerçek Host + Client testi aşağıda ayrı tutulmuştur. Fiziksel çit savunması veya Fusion AOI üzerinden tam ağ gizliliği eklenmedi.

## Değişen dosyalar

| Paket | Dosyalar |
|---|---|
| Stronghold ve ekonomi | `Assets/Scripts/Networking/NetworkStrongholdUpgrade.cs` (yeni); `Assets/Scripts/Base/StrongholdLevelController.cs`, `StrongholdVisualController.cs`, `BaseExpansionController.cs`, `BaseBoundary.cs`, `StrongholdDefenseZone.cs`; `Assets/Scripts/UI/StrongholdUpgradePanel.cs`; `Assets/Prefabs/MultiplayerBuildings/NetworkStronghold.prefab`, `Assets/Prefabs/StrongholdVisualRoot.prefab` |
| Fog | `Assets/Scripts/Visibility/FogGrid.cs`, `FogEntity.cs`, `RTSFogOfWar.cs` ve `Assets/Shaders/TerrainFog.shader` (yeni); `Assets/Scenes/MainWorld.unity`; dört network birim prefabı, TownCenter/Barracks/House ve Tree/Rock network prefabları |
| Görünürlük ve komutlar | `Assets/Scripts/Commands/AttackTarget.cs`, `AutoAttack.cs`, `ArrowProjectile.cs`, `UnitCommandDispatcher.cs`, `RTSUnitCommandController.cs`; `Assets/Scripts/Combat/UnitCombat.cs`, `RangedCombat.cs`; `Assets/Scripts/Networking/NetworkUnitMovement.cs`, `NetworkUnitState.cs`, `NetworkBuildingProduction.cs`, `NetworkHouseConstruction.cs`; `Assets/Scripts/Resources/ResourceGathering.cs`; `Assets/Scripts/BuildingS/Building.cs`, `BuildingSelection.cs`, `RTSBuildingController.cs`; `Assets/Scripts/Production/SpawnLocationSelectionController.cs` |
| Çit ve devriye | `Assets/Scripts/Base/BaseFenceController.cs`, `StrongholdPatrolController.cs` (yeni); `Assets/Prefabs/MultiplayerBuildings/BaseFenceSegment.prefab` (yeni); `Assets/Scripts/Units/UnitSelection.cs` içindeki mevcut UnitData erişimi |
| Kamera uyumluluğu | `Assets/Scripts/Camera/RTSCameraController.cs`: harita kenarında başlangıç odağının sonraki sınır clamp işlemiyle bozulması düzeltildi |
| Editor / kontroller | `Assets/Editor/StrongholdSystemsSetup.cs`, `StrongholdWorldValidation.cs` (yeni); `STRONGHOLD_VALIDATION.txt`, `STRONGHOLD_PREVIEW.png`, bu rapor; önceki rapora güncel rapor bağlantısı |

Yeni asset ve scriptlerin `.meta` dosyaları kaydedildi. Network prefablarının mevcut kimlikleri ve üretim referansları korundu; Unity bazı YAML bileşenlerini yeniden sıraladı.

## A — Multiplayer Stronghold yükseltmesi

NetworkStronghold prefabında başlangıçta yalnız NetworkObject, NetworkTransform ve görsel kök vardı. Ekonomi, seviye ve sınır bileşenleri eski sahne Stronghold'unda kalmıştı. Ayrıca StrongholdVisualRoot içindeki Level 1 referansı nested instance yerine prefab asset'ine işaret ediyordu; bu referans gerçek Level1MainBuild instance'ına düzeltildi.

NetworkStronghold artık kendi StrongholdLevelController, BaseExpansionController, BaseBoundary, StrongholdDefenseZone, BuildingSelection ve NetworkStrongholdUpgrade bileşenlerini taşır. Her instance kendi sahibinin InputAuthority değerini kullanır. Mevcut StrongholdUpgradePanel seçili ve kontrol edilebilir Stronghold'a bağlanır; ikinci panel oluşturulmadı. Mevcut seviye, sonraki seviye, sahip bakiyesi/maliyet, yeterlilik ve Host yanıtını bekleme durumu gösterilir.

İstek InputAuthority → StateAuthority RPC'siyle gider. Fusion kaynak filtresi sahipliği uygular. Host istek sıra numarasını, beklenen mevcut seviyeyi, üst seviye sınırını, prefab referanslarını ve oyuncunun NetworkPlayerEconomy hesabını doğrular. Maliyet ResourceWallet üzerinden atomik düşer. Yinelenen sıra numarası tekrar işlenmez; aynı eski seviyeyi bekleyen başka bir istek de yeni seviyeye yanlışlıkla uygulanmaz. Başarısız işlemde ekonomik iade, görsel geri alma denemesinden önce yapılır.

Seviye `[Networked] Level` durumudur. Görseller ve sınırlar Spawned/Render sırasında bu durumdan uygulanır. Bu yapı geç katılan replica'nın snapshot'taki seviyeyi uygulaması için hazırlanmıştır; gerçek geç katılma testi yapılmadı.

Gerçek veri: `Assets/Data/StrongholdUpgradeCosts.asset` içinde 1→2 maliyeti **200 Wood + 150 Stone**, 2→3 maliyeti **400 Wood + 300 Stone**. Kodda bu tutarlar sabitlenmedi. BaseExpansionController'ın mevcut değerleri kullanıldı: dış boyut 50, iç boyut 20, seviye başına çarpan 1.5. Level 3'te tam sınır boyutları 112.5 ve 45 olur.

Level1MainBuild, Level2Additions ve Level3Additions korunur; yükseltme önceki seviyeleri silmez. Boyut değişimi çitlere ve devriye rotasına bildirilir. Stronghold görüş yarıçapı genişleyen iç sınırı da dikkate alır. Eski offline Stronghold'un yalnız görsel alt kökü network oturumu sırasında gizlenir, eski nesneden yükseltme/seçim kapatılır; GameManager, ResourceManager ve sınır bileşenleri silinmez. Oturum bitince önceki görsel aktiflik durumu geri alınır.

## B — Oyuncuya özel Fog of War

Terrain boyutuna göre **128×128 grid**, yaklaşık 200×200 haritada 1.56 birim hücre ve **0.2 saniye** güncelleme aralığı kullanılır. Her oyuncunun görünen/keşfedilen dizileri ayrıdır. Host aktif oyuncuların haritalarını komut doğrulaması için hesaplar; Client yalnız kendi haritasını hesaplar. Keşif verisi birbirine aktarılmaz.

Durumlar: keşfedilmemiş bölgede koyu maske; keşfedilmiş fakat görünmeyen bölgede daha düşük opaklık; anlık görüşte saydam maske. Terrain'e uyan mesh ve mevcut URP üzerinde küçük bir shader kullanılır. Fog nesnesinin Collider veya Canvas'ı yoktur; UI tıklamalarını engellemez. Görüş daireseldir; bina/tepe arkasına fiziksel görüş çizgisi hesabı yapılmaz.

FogEntity bileşenleri bir kayıt listesi kullanır; her kare bütün sahne taranmaz. Varsayılan Inspector görüşleri Worker/Builder 14, Soldier 18, Archer 20, TownCenter/Barracks/House 26 ve Stronghold en az 30 birimdir. Bitmemiş House görüş üretmez. Stronghold görüşü iç sınır büyüdükçe gerektiğinde artar. Offline oyunda fog etkinleştirilmez.

Gizli düşmanların Renderer'ları ve dünya sağlık Canvas'ları yerelde gizlenir. Fizik collider'ları sırf görünmez oldukları için Host simülasyonundan kaldırılmaz. Gizli collider'a tıklama dünya hareket komutunda terrain noktasına çevrilir. Gizli hedeflere manuel saldırı, otomatik hedef seçimi, takip ve yeni hasar işlemi uygulanmaz. Oklar hedef görüş dışına çıkınca onu takip etmez; atıcının sahibi atıcı öldükten sonra da saklanır. Client saldırı görsel RPC'leri de yerel görünürlüğe uyar.

Üretim/House yerleşimi görünür bir nokta ister; görünmeyen noktadaki çarpışmalar sorgulanarak gizli nesne bilgisi çıkarılmaması için Host görünürlüğü occupancy kontrolünden önce doğrular. Başarısız üretimde mevcut uyarı ve menünün açık kalması davranışı korunur. Kaynak toplama komutları da görünür hedefle başlatılır.

**Bu, tam ağ gizliliği değildir.** Mevcut Fusion nesne replikasyonu korunuyor; gizli nesnelerin transform/can/seviye verileri Client belleğine ulaşabilir. Renderer gizlemek ve Host komutlarını doğrulamak, kötü niyetli Client'ın verileri incelemesini engellemez. AOI/interest management ile veriyi hiç göndermeme bu pakette uygulanmadı. İlerideki başka tüketiciler oyuncu görüşüne bağlı `RTSFogOfWar.CanSee` sorgusunu kullanmalı; ham scene/network nesne listesi görünür bilgi sayılmamalı. Agent/MCP/RAG sistemi eklenmedi.

## C — Çit asset araştırması ve yerleşim

Assets genelinde Fence / Wooden / Palisade / Wall / Gate / Fortification adlarıyla arandı. Bu çalışma kopyasında LowPolyMedievalEurope adlı ayrı bir klasör bulunmadı. Slavic World Free altında prefab ve FBX alternatifleri bulundu. Üç aday Unity'de render edilip gerçek Renderer bounds ve Collider sayısıyla incelendi.

Seçilen kaynak asset'in tam yolu:

`C:/Users/yusuf/AgeOfEmpires/Assets/EmaceArt/Slavic World Free/Prefabs/Fence/Plank2/EA03_Fence_Plank_02a_PRE.prefab`

Başlıca alternatifler:

- `C:/Users/yusuf/AgeOfEmpires/Assets/EmaceArt/Slavic World Free/Prefabs/Fence/Plank2/EA03_Village_Fence_01a_PRE.prefab` — yaklaşık 0.27×1.76×5.19; açık korkuluk biçimi, tahkimat görünümü daha zayıf.
- `C:/Users/yusuf/AgeOfEmpires/Assets/EmaceArt/Slavic World Free/Prefabs/Fence/Wall/EA03_Fence_Wall_01b_PRE.prefab` — yaklaşık 5.01×3.56×1.76; daha kalın, ağır ve yüksek duvar biçimi.
- `C:/Users/yusuf/AgeOfEmpires/Assets/EmaceArt/Slavic World Free/Prefabs/Fence/Wall/EA03_Fence_WallGate_01a_PRE.prefab` — gate alternatifi; bu aşamada dört açık geçiş tercih edildi, kapı mekaniği eklenmedi.

Seçilen plank kaynak modeli yaklaşık 4.00×3.04×0.28 ve bir MeshCollider içeriyor. Orijinal paket değiştirilmeden yeni `Assets/Prefabs/MultiplayerBuildings/BaseFenceSegment.prefab` oluşturuldu: yükseklik 1.6, segment uzunluğu yaklaşık 2.104, merkez/taban pivotu normalize, Ignore Raycast layer. MeshCollider kaldırıldı; NavMeshObstacle yok. Orijinal LOD'un son eşiği 0.18 olduğundan RTS kamerasında model kayboluyordu; yalnız yeni prefabın LOD eşikleri 0.12 / 0.04 / 0.005 olarak ayarlandı.

**Çitler görsel sınırdır, fiziksel engel değildir.** Birimler çit gövdesinden de geçebilir; hasar önleyen duvar veya açılıp kapanan kapı davranışı yok. Bu tercih mevcut kaynak toplama, üretim ve NavMesh yollarını kapatmamak için yapıldı. Dört girişin her birinde altı birim açıklık bırakılır; fiziksel kapı engeli bulunmaz.

İç çit StrongholdDefenseZone, dış çit BaseBoundary boyutlarından türetilir. Harita kenarındaki üslerde büyük dış sınır terrain'in dört birim içindeki yürünebilir alanla kesiştirilir; böylece çit harita dışına gitmez ve girişin iki yanında yürünebilir alan kalır. Mevcut mantıksal BaseExpansion boyutları değiştirilmez. Bina Renderer footprint'leriyle çakışan segmentler atlanır; bu nedenle standart dört girişe ek açıklıklar oluşabilir. İnşaat bitişi, yeni bina ve seviye değişiklikleri çitlerin yeniden değerlendirilmesini sağlar. Çitler replike seviye ve aynı bina geometrisinden yerelde türetilir; yüzlerce ayrı NetworkObject üretilmez.

## D — Otomatik Soldier devriyesi

StrongholdPatrolController yalnız StateAuthority'de çalışır. Sahiplik ve mevcut UnitData.unitName sınıflandırmasıyla yalnız yaşayan **Soldier** birimleri sayılır. 10 altında sıfır; 10 ve üzerinde yaklaşık **%25** ayrılır: 10→2, 15→4, 20→5. Uygun boş asker yoksa oyuncu emirlerini keserek kota zorlanmaz.

Rota dış üs çitinden değil **iç StrongholdDefenseZone** sınırından, varsayılan üç birim içerideki çevre noktalarından hesaplanır. Noktalar ve aralarındaki NavMesh yolları doğrulanır; bina footprint'leri içindeki noktalar kullanılmaz. En az üç geçerli nokta bulunamazsa görev başlatılmaz ve uyarı loglanır. Yapı/seviye değişiminde rota yeniden hesaplanır.

Devriyedeki Soldier hareket ederken mevcut AutoAttack taramasını sürdürebilir. Görünür düşman algılanınca mevcut AttackTarget/UnitCombat akışına geçer. Düşman ölür, görünmez olur veya iç sınırın 12 birim dışındaki kovalama sınırını aşarsa hedef bırakılır ve devriyeye dönülür. Yeni savaş/hasar sistemi kurulmadı.

Manuel hareket/saldırı mevcut komut yolunda uygulanır; asker devriyeden çıkar ve 20 saniyelik yeniden görevlendirme beklemesi başlar. Manuel saldırı/hedef veya hareket devam ederken asker boş sayılmaz. Kadro saniyede bir, rota adımları yaklaşık 0.25 saniyede değerlendirilir. Asker ölür ve sayı 10 altına düşerse otomatik görevler kaldırılır. Aynı asker farklı koordinatörlere aynı anda atanamaz; görevli askerin patrolHome bilgisi ikinci atamayı engeller. P tuşu veya manuel devriye komutu eklenmedi.

## Inspector ve çalıştırma

MainWorld, NetworkStronghold, bütün ilgili FogEntity bileşenleri, shader, sınırlar, maliyet ScriptableObject'i ve yeni çit prefabı Unity Editor ile kaydedildi. Yeni zorunlu elle bağlantı yok. StrongholdUpgradePanel mevcut UI bağlantılarını kullanır.

İsteğe bağlı ayarlar:

1. Birim/bina network prefabında FogEntity → Sight Radius.
2. MainWorld/PhotonManager üzerinde RTSFogOfWar → Resolution, Update Interval, Terrain, Fog Shader.
3. NetworkStronghold/BaseFenceController → segment prefabı/uzunluğu ve Gate Width.
4. NetworkStronghold/StrongholdPatrolController → Minimum Soldiers, Patrol Fraction, Route Inset, Chase Margin.
5. Mevcut BaseExpansionController → boyutlar/çarpan; StrongholdUpgradeCosts asset → maliyetler.

Editor menüleri: `RTS > Validation > Run Stronghold Fog Fence Patrol Checks` yerel Fusion Single simülasyonunu, `Run Offline Systems Checks` önceki toplama/savaş/UI paketini çalıştırır. İlk test Photon odası açmaz, kontrollü fixture'lar için kaynak ekler ve birimleri doğrudan spawn eder; normal maç başlangıcı/nüfus değerini ölçmez. Test sonunda Play Mode'dan çıkar, sahne ve başlangıç kaynakları geri yüklenir. Önizlemedeki nüfus bu test fixture'ına aittir.

## Doğrulama ve açık sınırlar

Son çalışmada **42 yerel Fusion kontrolü + 27 offline regresyon kontrolü geçti; başarısız kontrol yok.** Tam sonuçlar `STRONGHOLD_VALIDATION.txt` ve `MULTIPLAYER_VALIDATION.txt` dosyalarındadır. C# runtime/Editor derlemesi, Fusion IL weaving ve URP fog shader derlemesi Unity içinde kontrol edildi. Üretilen assembly içindeki yükseltme RPC invoker'ı ve network Level alanı ayrıca doğrulandı.

Yerel pakette gerçek Fusion Single authority/RPC/spawn kullanılır: iki sahipli ekonomi ve Stronghold bağımsızlığı, maliyet/tekrar/ret/maksimum seviye, birikimli görseller, sekiz NavMesh giriş geçişi, çit genişlemesi/LOD, fog durumları ve gizli hedef reddi; 10 Soldier eşiği, hareket hâlinde tehdit algılama, hedefi kaybetme, manuel komut ve ölüm sonrası görev kaldırma kontrol edilir. Aynı pakette mevcut ağ üretimi ve House +5 kapasitesi de çalıştırıldı. Son oyun görüntüsü `STRONGHOLD_PREVIEW.png` dosyasında incelendi.

**Gerçek iki makine Host + Client, gecikme/paket koşulları ve geç katılma snapshot'ı çalıştırılmadı.** Client render zamanlaması, iki ekrandaki son çit eşleşmesi ve gerçek Client yükseltme isteği hâlâ birlikte test edilmeli. Çitler fiziksel savunma sağlamaz; fog tam ağ gizliliği sağlamaz; görüşte fiziksel occlusion hesabı yoktur. Ulaşılamayan rota için görevin ertelenmesi bilinçli davranıştır. EXE build, commit, push, asset indirme veya paket kurulumu yapılmadı.

## Tek Host + Client canlı test akışı

1. Aynı sürümle bağlanın. Her oyuncuda 7/10, doğru başlangıç dağılımı, Level 1 Stronghold, iki çit ve dört yön girişi kontrol edilsin. İki kamera kendi üslerini göstersin; WASD/zoom ve HUD çalışsın.
2. Her oyuncu kendi Stronghold'unu seçsin. Panel mevcut/sonraki seviyeyi ve gerçek maliyeti göstersin. Rakip Stronghold seçilerek yükseltilemesin; eski offline Stronghold görünmesin/harcama yapamasın.
3. Önce yalnız Host 1→2 yükseltsin. İki ekranda aynı ek yapılar/çitler belirsin; Host'tan 200 Wood/150 Stone düşsün, Client hesabı/seviyesi sabit kalsın. Sonra Client aynı işlemi yapsın. Yetersiz kaynak ve hızlı tekrar denensin; çift harcama olmasın.
4. Kaynak toplayıp 2→3 yükseltin. Level 1/2 yapıları kalsın, sınırlar ve görüş büyüsün; girişler açık kalsın. Level 3 sonrası işlem reddedilsin. Desteklenen yeniden bağlanma düzeninde mevcut seviye snapshot'ı ayrıca kontrol edilsin.
5. Bir Worker ile yalnız bir oyuncu keşif yapsın. Onun keşif haritası açılırken diğer oyuncununki açılmasın. Worker dönünce arazi keşfi hatırlansın; düşmanın güncel hareketleri, sağlık çubuğu ve ok/kılıç görselleri görüş dışında görünmesin. Gizli hedefe saldırı ve görünmeyen noktaya üretim/inşaat reddedilsin; başarısız üretim menüsü açık kalsın.
6. Worker, Builder, Soldier ve Archer'ı her iki sınırdaki N/S/E/W açıklıklardan geçirin. Farklı ölçekli kaynak toplama, üretim konumu ve House inşası çit nedeniyle kilitlenmesin. House +5 yalnız sahibinde ve doğru kaynak hesabından oluşsun.
7. Kapasiteyi House'larla en az 20'ye çıkarıp her oyuncuda toplam 10 Soldier üretin. 9 Soldier'da devriye olmasın; 10'da 2–3 Soldier yalnız kendi Stronghold çevresinde dolaşsın. Worker/Builder/Archer sayıları kotayı değiştirmesin.
8. Görünür düşmanla devriyeyi kesintiye uğratın; mevcut savaş çalışsın. Düşman ölünce/uzaklaşınca/görüşten çıkınca takip kesilip rota sürsün. Devriyedeki askere manuel hareket ve saldırı verin; komut geri alınmasın. Soldier sayısını 9'a düşürün; otomatik görevler kaldırılsın.
9. Devriye aktifken Stronghold yükseltin; yeni sınır etrafında rota oluşsun. İki oyuncunun askerleri karşı üssü kendi devriye merkezi saymasın. İki ekranın can, ölüm, hareket, ekonomi, çit ve yükseltme görüntüleri karşılaştırılsın.
