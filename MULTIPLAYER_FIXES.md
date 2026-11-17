# Multiplayer hata düzeltmeleri

## Değişiklikler ve nedenleri

1. Üretim: Önceki kod Client RPC gönderimini kabul olarak sayıyor, Host ret nedenini göndermiyor ve coroutine içindeki Spawn exception durumunda rezervasyonu geri almıyordu. Üretim artık Host tarafında TickTimer/FixedUpdateNetwork ile tamamlanır. InputAuthority RPC filtresi ve binanın üretim listesi doğrulanır; konum, engel, kaynak ve nüfus kontrol edilir. Client istek numaraları tekrar işlenmez. Ret ve spawn hatası ilgili oyuncuya RPC ile bildirilir. Spawn başarısızlığı veya üretici despawn durumunda bekleyen siparişler iade edilir.
2. Birim konumu: NavMeshAgent prefabın kayıtlı konumunda Awake sırasında etkinleşiyordu; Client kopyası da NetworkTransform ile aynı transformu yazabiliyordu. Agent artık Awake sırasında kapalı, Spawned sonrasında yalnızca StateAuthority tarafında etkin ve gerçek spawn konumuna Warp edilir. Spawn/replica logları NetworkId, sahip ve konumu gösterir; aktif renderer yoksa ayrıca hata yazılır. Bu nedenin iki makinede görünürlük üzerindeki sonucu canlı oturumda doğrulanmalıdır.
3. Başlangıç dağılımı: Offsetler marker ölçeğinden bağımsız hesaplanır, aday yükseklik terrain üzerinden alınır. Her aday küçük NavMesh örnekleme yarıçapı, üs mesafesi, bina/çarpışma ve önceki birimlerden en az 2.5 birim ayrılık kontrolünden geçer. Yakında uygun nokta yoksa uzak/üst üste konuma sessiz fallback yapılmaz; hata kaydı üretilir.
4. HUD: Ortak toplamı yazan PopulationUI metni multiplayer sırasında gizlenir. ResourceManager üzerindeki mevcut oyuncuya özel gösterge korunur. ResourceManager ve GameManager kapatılmaz; offline metni korunur.
5. House: Offline prefab korunarak NetworkHouse prefabı eklendi. MainWorld sahnesindeki RTSBuildingController.networkHousePrefab referansı bağlandı. Builder InputAuthority RPC isteğini Host doğrular; sahibin NetworkPlayerEconomy hesabından maliyet alınır ve Runner.Spawn kullanılır. Mevcut BuildCommand korunur. İnşaat Host'ta yürür, durum Client'a NetworkHouseConstruction ile aktarılır; tamamlanan House sahibine yalnızca bir defa +5 kapasite verir. Mevcut tasarımda yıkımda kapasite geri alma kuralı bulunmadığından eklenmedi.
6. Üretim uyarısı: Ret mesajı gerçek Host sonucundan gelir. Başarısız girişimden sonra konum seçimi biter, bina seçimi/menu korunur. Yerleştirme tıklamasının mouse-release olayı da tüketilerek menünün dolaylı kapanması önlenir. ESC davranışı korunur; offline kaynak yetersizliği de uyarı gösterir.

## Doğrulama

- Unity 6000.6.0f1 ve projedeki Fusion 2.1.4 kütüphaneleri ile C# derlemesi başarılı.
- Açık Unity Editor Logs/Editor.log kaydında script derlemesi ve Fusion.CodeGen.ILWeaverBindings çalışması doğrulandı; Assembly-CSharp.dll yeni House sınıfını ve RPC invoker/weaving metadata'sını içeriyor.
- Yeni House prefabının NetworkObject, NetworkTransform, NetworkHouseConstruction ve sahne referansları kontrol edildi. FusionPrefab etiketi mevcut; Inspector'da yeni bağlantı gerekmiyor.
- git diff --check başarılı.
- İki oyunculu canlı Photon oturumu çalıştırılmadı. Aşağıdaki davranışlar hâlâ oyun testi gerektirir.

## Host / Client kontrol listesi

- Her iki üs çevresinde 3 Worker, 2 Builder, 1 Soldier, 1 Archer ayrı ve yürünebilir noktalarda; HUD 7/10.
- Host ve Client kendi Town Center/Barracks'ından dört birim türünü üretsin. İki ekranda NetworkId/konum eşleşsin, yalnız sahibi seçip hareket ettirebilsin. Rakip bina üretimi reddedilsin.
- Nüfus 10/10 iken istek: ilgili oyuncuda “Population limit reached! Build a House.”; menü açık, konum seçimi kapalı, sonraki harita tıklamalarında eski üretim tekrarlanmasın. Kaynak yetersizliğini Client üzerinde de dene.
- Üretim süresinde hedefi bloke et: spawn gerçekleşmesin, maliyet ve nüfus iade edilsin. Üretici despawn durumunda bekleyen rezervasyonlar iade edilsin.
- Her iki oyuncu ayrı House inşa etsin: maliyet yalnız sahibinden alınsın, inşaat iki ekranda görünsün, kapasite yalnız sahibinde 10'dan 15'e çıksın ve tekrar artmasın.
- Offline üretim, ESC iptali, hareket, savaş, Stronghold yükseltmesi ve kaynakların ortak yok olması için regresyon kontrolü yap.
