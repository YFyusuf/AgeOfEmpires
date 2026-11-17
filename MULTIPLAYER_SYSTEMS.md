# RTS multiplayer geliştirmeleri

Sonraki görevde Stronghold multiplayer entegrasyonu, Fog of War, çitler ve otomatik devriye eklendi. Güncel ayrıntılar ve sınırlar: [STRONGHOLD_SYSTEMS.md](STRONGHOLD_SYSTEMS.md). Aşağıdaki kayıt önceki görevin sonuçlarını anlatır.

Altı geliştirme uygulandı. Unity 6000.6.0f1 / Fusion 2.1.4 derlemesi ve IL weaving başarılı; Unity Play Mode yerel doğrulama paketinde 27 kontrol geçti. Host + Client canlı Photon oturumu bu çalışmada açılmadı. Canlı ağ davranışı aşağıdaki ortak testten sonra onaylanmalıdır.

## Dosyalar ve yapılan işler

| Geliştirme | Değiştirilen / eklenen dosyalar |
|---|---|
| Seçilen birim paneli | `Assets/Scripts/UI/RTSPlayerHUD.cs` (yeni), `Assets/Scripts/Units/UnitSelection.cs`, `Assets/Scripts/Selection/RTSSelectionController.cs`, `RTSSelectionBox.cs`; dört offline ve dört network birim prefabındaki UnitData referansları |
| Collider çevresinden kaynak toplama | `Assets/Scripts/Resources/ResourceNode.cs`, `ResourceGathering.cs`, `Assets/Prefabs/MultiplayerResources/NetworkRockResource.prefab`, `NetworkTreeResource.prefab` |
| Client kaynak toplama ve ekonomi | `Assets/Scripts/Networking/NetworkResourceState.cs` (yeni), `NetworkUnitMovement.cs`, `NetworkPlayerEconomy.cs`, `Assets/Scripts/Commands/UnitCommandDispatcher.cs`, `RTSUnitCommandController.cs`, `Assets/Scripts/BuildingS/BuildingConstruction.cs` |
| Multiplayer savaş | `Assets/Scripts/Networking/NetworkUnitState.cs` (yeni), `Assets/Scripts/Units/UnitTeam.cs`, `Assets/Scripts/Commands/UnitHealth.cs`, `AttackTarget.cs`, `AutoAttack.cs`, `ArrowProjectile.cs`, `Assets/Scripts/Combat/UnitCombat.cs`, `RangedCombat.cs`, dört network birim prefabı |
| Başlangıç kamera yönü | `Assets/Scripts/Networking/NetworkCameraStartFocus.cs`, `Assets/Scripts/Camera/RTSCameraController.cs` |
| Açılır kaynak paneli | `RTSPlayerHUD.cs`, `NetworkPlayerEconomy.cs`, `Assets/Scenes/MainWorld.unity` |
| Yerel kontroller | `Assets/Editor/MultiplayerSystemsValidation.cs` (yeni), `MULTIPLAYER_VALIDATION.txt` |

Network prefabları: `NetworkWorkerUnit`, `NetworkBuilderUnit`, `NetworkSoldierUnit`, `NetworkArcherUnit`. Offline etiket referansları: `WorkerUnit`, `BuilderUnit`, `SoldierUnit`, `ArcherUnit`. Yeni scriptlerin `.meta` dosyaları da eklendi.

## Gerçek nedenler ve düzeltmeler

### Kaynak toplama

- `UnitCommandDispatcher.ExecuteInteraction` yerel `GatherCommand`/`AttackCommand` çalıştırıyordu; normal hareketin aksine bu etkileşimler Host'a RPC ile gitmiyordu. Client NavMeshAgent'ı önceki düzeltmede doğru biçimde kapatıldığı için Client üzerinde yerel toplama başlatmak yetkili bir işlem oluşturmuyordu.
- `ResourceGathering` kaynağın pivotuna hareket ediyor ve yalnız agent'ın kalan yol mesafesine bakıyordu. Yolun tamlığı veya gerçek collider'a olan mesafe kontrol edilmiyordu. Büyük kaya, ofset pivot ve farklı ölçekler bu varsayımı bozuyordu.
- `NetworkRockResource` BoxCollider X boyutu negatifti: -2.2200594. Pozitif boyuta düzeltildi. Ağaç collider merkezi de pivottan farklı; yaklaşım artık bu farkı hesaba katıyor.
- Toplanan miktar ortak `ResourceManager` hesabına gidiyordu. `ResourceNode.Gather` de ağ nesnesinde normal `Destroy` çağırıyordu; Host yetkisi ve `Runner.Despawn` açıkça uygulanmıyordu.

Artık Worker üzerindeki InputAuthority RPC'si hedefi NetworkId ile Host'a iletir. Host kaynak ve Worker bileşenini doğrular; collider çevresindeki 24 adaydan agent türüne uygun, tam NavMesh yolu bulunan en kısa yaklaşımı seçer. Yaklaşım collider dışında, gerçek toplama mesafesi içindedir. Büyük bir toplama yarıçapı veya engelleri kapatma kullanılmadı. Ulaşılamayan hedefler açıklayıcı log ile iptal edilir.

Host her aralıkta kalan miktarı sınırlar, yalnız Worker sahibinin `NetworkPlayerEconomy` hesabını kredilendirir ve kaynağı azaltır. Ekonomiye ekleme reddedilirse kaynak tüketilmez. Sıralı Unity ana-thread işlemleri son miktarı paylaşır; negatif hasat isteği ve negatif kaynak miktarı engellenir. Tükenen ağ kaynağı Host tarafından `Runner.Despawn` ile kaldırılır. Yeni hareket/saldırı/inşaat komutları veya ölüm toplama işlemini keser. `NetworkResourceState` kalan miktarı Client'a taşır. Haritanın rastgele üretim algoritması değiştirilmedi.

### Savaş

- Soldier ve Archer network prefablarının `teamId` değeri 1'di. `UnitTeam.IsEnemy` yalnız bu sabit sayıyı karşılaştırdığından iki oyuncu birbirini dost görüyordu.
- `AutoAttack`, `AttackTarget`, `UnitCombat`, `RangedCombat` yetki filtresine sahip değildi. `UnitHealth` yalnız yerel değişken tutuyor, ölümde normal `Destroy` yapıyordu.
- Archer prefabında `AttackTarget` yoktu; manuel `AttackCommand` bu bileşene ihtiyaç duyuyordu. Otomatik Archer dalı da yalnız o anda menzildeki hedefe ateş ediyor, ortak takip akışına katılmıyordu.

Ağ birimlerinin düşmanlığı artık aynı Runner içindeki geçerli InputAuthority sahipleri üzerinden belirlenir; offline teamId davranışı korunur. Bu nedenle iki network prefabının Inspector teamId değerinin aynı kalması ağda dost oldukları anlamına gelmez. Tekli/çoklu seçim de ağda sahipliği esas alır.

Mevcut saldırı sistemi korunarak hedef seçimi, takip ve hasar StateAuthority ile sınırlandı. Archer'a mevcut AttackTarget eklendi; hedef takip mesafesi RangedCombat menzilinden alınır. `NetworkUnitState` can ve nişan durumunu senkronize eder; kılıç ve ok görsellerini RPC ile Client'a iletir. Client oku yalnız görseldir, hasar vermez. Gerçek hasar mevcut Host projectile çarpışmasında bir kez uygulanır. Can barları mevcut OnHealthChanged olayını kullanır. Ölüm Host'ta Runner.Despawn üzerinden gerçekleşir ve sahibinin nüfusu serbest bırakılır. Worker/Builder'a otomatik saldırı eklenmedi.

### Kamera ve UI

Kamera başlangıcında yalnız Player 2'ye öteleme yapmak yerine her oyuncunun kendi üssünden rakip üsse yatay doğrultu hesaplanır. RTS eğimi ve yükseklik korunarak kendi üs kamera merkezine alınır. Kamera yerel kalır; ağdan senkronize edilmez. WASD, zoom ve mevcut harita sınırı kodu korunur. UI üzerindeki sürükleme/scroll ve sağ tıklamalar dünya hareket komutu oluşturmaz.

Yeni HUD mevcut GameManager üzerindeki sahne bileşenidir. Play sırasında kendi Canvas, CanvasScaler, koyu yuvarlatılmış paneller, yazılar, dört küçük kaynak ikonu ve çanta düğmesini oluşturur. Seçim paneli alt ortada; kaynak paneli sağdadır. Üçüncü taraf paket veya harici asset indirilmedi.

Birim adı teknik prefab adından değil atanmış UnitData.DisplayName'den gelir. Çoklu seçim yalnız SelectedUnits listesi ve SelectionChanged olayı üzerinden gruplanır. Kaynak paneli oyuncunun NetworkPlayerEconomy örneğine bağlanır; kaynak değişimleri Fusion OnChangedRender/ResourcesChanged bildirimlerinden gelir. Ekonomi örnekleri Spawned/Despawned kayıtlarıyla bulunur; UI her kare bütün ekonomi nesnelerini taramaz. Offline kaynak gösterimi mevcut ResourceManager olayını kullanır. Yeni bakiye sayacı yoktur.

## Inspector bağlantıları

MainWorld GameManager nesnesine RTSPlayerHUD bağlandı. Dört network birime NetworkUnitState; Worker/Builder'a eksik UnitTeam; NetworkArcherUnit'a AttackTarget; iki kaynak prefabına NetworkResourceState eklendi. NetworkObject.NetworkedBehaviours listeleri güncellendi. Sekiz birim prefabının UnitData referansları bağlandı. Elle tamamlanacak yeni Inspector alanı yok. Bu bağların bir kısmı yalnız metin kontrolüyle bırakılmadı: Unity import ve yerel prefab testleri de geçti.

Önceki üretim ve House prefabları/üretim kuyruğu yeniden yazılmadı. Stronghold Level 1/2/3 kodu değiştirilmedi. Mevcut StrongholdLevelController hâlâ ResourceManager kullanıyor; oyuncuya özel multiplayer yükseltme entegrasyonu hazır değil. Bu nedenle multiplayer kaynak panelinin Stronghold harcamasını takip ettiği iddia edilmiyor. Bu ayrı entegrasyon bu göreve eklenmedi.

## Gerçekten çalıştırılan kontroller

- Unity'nin mevcut kütüphaneleriyle doğrudan C# derlemesi başarılı.
- Unity Editor runtime ve Editor assembly derlemeleri başarılı. Son derlemede Fusion.CodeGen.ILWeaverBindings çalıştı. Üretilen Assembly-CSharp.dll içinde NetworkUnitState, NetworkResourceState, RPC_RequestGather/Attack ve görsel RPC invoker'ları doğrulandı.
- Play Mode'da kaynak paneli elle açılıp kapatıldı; gerçek offline değerler 200 Wood / 200 Stone / 20 Gold / 200 Food görüntülendi. Kapalıyken çanta düğmesi kaldı.
- `RTS > Validation > Run Offline Systems Checks` çalıştırıldı: **27 PASS**, son çalışmada başarısız kontrol yok. Tam çıktı `MULTIPLAYER_VALIDATION.txt` dosyasındadır.
- Bu paket gerçek baked NavMesh üzerinde Worker'ın ölçekli/ofsetli collider kenarına gidip 10 odun toplamasını, kaynak nesnesinin tükenmesini, yeni hareketle toplamanın iptalini, son 15 kaynağın 10+5+0 paylaşımını; seçim gruplamasını/gizlenmesini; ters kamera yönlerini; melee cooldown ve gerçek Archer projectile hasarını kontrol eder.
- `git diff --check` başarılı. EXE build, commit veya push yapılmadı.

Yerel testlerde kullanılan offline birimler ve sentetik kaynaklar test sonunda temizlenir; Play Mode'dan çıkıldığında sahne/başlangıç ekonomisi geri yüklenir. Bu paket bir multiplayer testi değildir.

## Birlikte yapılacak tek Host + Client test oturumu

1. Aynı sürümle Host ve Client bağlanın. İki tarafta 7/10 ve 3 Worker + 2 Builder + 1 Soldier + 1 Archer, doğru üretim/House referansları ve karşılıklı kamera yönü kontrol edilsin. WASD/zoom ve panel üzerindeki tıklamalar denensin.
2. Her oyuncu ayrı Worker, Soldier ve karışık gruplar seçsin. Adlar/sayılar doğru, seçim kalkınca panel gizli olsun. Rakip birim seçilemesin; rakip can barı görünsün.
3. Kaynak panellerini açık tutun. Host bir ağacı, Client farklı büyük bir kayayı toplasın. Her hasatta yalnız sahibin bakiyesi değişsin. Her oyuncu farklı konum/ölçekte en az üç ağaç ve üç kaya denesin; erişilemeyen olursa Worker ve kaynak koordinatlarını/logunu kaydedin.
4. İki oyuncunun Worker'larını aynı kaynağa gönderin. Son miktar paylaşılsın; eksi miktar veya çift kredi oluşmasın; tükenen nesne her iki ekrandan kalksın. Hedefi Worker ulaşmadan tüketin, toplama sırasında yeni hareket verin ve bir Worker'ı öldürün; eski toplama sürmesin.
5. Soldier'ları karşı karşıya yaklaştırın: iki taraf da düşman algılayıp takip/hasar versin. Client sağ tıkla kendi askerine düşman hedefi göstersin; hedefi seçmesi gerekmesin. Aynı oyuncunun askerleri birbirine vurmasın. Worker/Builder otomatik saldırmasın.
6. Archer'ları karşılaştırın ve Soldier'a saldırtın. Ok/nişan/kılıç görselleri iki ekranda görünsün. İki ekrandaki HP ve ölüm aynı sonucu versin; Client ayrıca hasar uygulamasın. Hedef öldüğünde takip dursun; hareket emri eski saldırıyı kessin. Ölümde yalnız sahibin nüfusu azalsın.
7. Her oyuncu birim üretsin ve House tamamlasın. Panel yalnız ilgili oyuncunun harcamasını göstersin; nüfus rezervasyonu, başarısız üretimde uyarı/menünün açık kalması ve House başına yalnız sahibine +5 kapasite korunsun.
8. Panelleri kapatıp açın; farklı çözünürlüklerde HUD/üretim menüsü/sağlık çubukları çakışmasın. İki ekrandaki ekonomi değerlerini loglarla karşılaştırın.

Canlı oturumda RPC kabul/retleri, gecikme altında görseller, Host/Client can ve kaynak senkronizasyonu henüz doğrulanmadı. Rastgele üretilen haritadaki bütün kaynakların NavMesh erişilebilirliği bu yerel örnek testinden çıkarılamaz; geçerli yaklaşım yoksa sistem loglayıp iptal eder, engelleri kaldırmaz. Yeni oyun özelliklerine geçmeden bu oturum yapılmalıdır.
