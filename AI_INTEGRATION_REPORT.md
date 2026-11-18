# CSE-377 AI Strategic Commander — uygulama ve doğrulama raporu

## 1. Genel durum

Gerçek akış uygulandı: Unity oyuncu sorusu → Host kimlik/görünürlük kontrolü → güvenli snapshot → yerel Python Gateway → Ollama qwen2.5:7b → resmi MCP istemcisi/özel sunucu → ilgili RAG kayıtları → yapılandırılmış plan → oyuncu onayı/ret → güncel Host doğrulaması → mevcut ücretli oyun komutları.

Yerel Play Mode'da gerçek model mevcut Barracks kimliğini buldu, bir Soldier planı üretti, plan onaylandı, 75 Wood harcandı ve normal üretim süresi sonunda gerçek Soldier oluştu. Kontrol sahnesindeki Soldier sayısı önce1, kontrollü üretimden sonra2, gerçek LLM planından sonra3 oldu. Bu gerçek Fusion Single oturumudur; iki bilgisayarlı Host/Client testi olduğu iddia edilmez.

Altı MCP aracı,18 gerçek bilgi kaydı, katı ActionPlan şeması, onay/ret/tekrar koruması ve otomatik testler vardır. Kaynak taşıyarak fiziksel teslim döngüsü uygulanmadı. İki örnekli AI/maç sonucu testi, Windows EXE build/çalıştırması ve son IEEE/slayt teslimi doğrulanmadı. Projenin tamamının her ortamda sorunsuz olduğu iddia edilmez.

## 2. Değişen dosyalar

Yeni C# dosyaları (`.meta` dosyalarıyla):

- `Assets/Scripts/AI/AiActionPlan.cs`: DTO'lar ve katı orijinal-JSON şema kontrolü.
- `AiSafeSnapshot.cs`: Host'a özgü güvenli veri çıkarımı.
- `AiNetworkBridge.cs`: hedefli statik Fusion istek/yanıt RPC'leri.
- `AiGatewayClient.cs`: asenkron, iptal edilebilir, sabit loopback HTTP.
- `AiCommanderService.cs`: oturum/sahip bazlı istek ve plan yaşam döngüsü.
- `AiCommanderPanel.cs`: soru, yanıt, gerekçe, gerçek maliyet, JSON, onay/ret arayüzü.
- `GameActionValidator.cs`: güncel gameplay doğrulaması ve normal komut adaptörleri.
- `MatchResultService.cs`: üç çekirdek bina kaybını izleyen maç sonucu.
- `Assets/Editor/AiProjectSetup.cs`: mevcut bina prefablarına mevcut sağlık/takım/ağ bileşenlerini ekleyen idempotent hazırlık.
- `Assets/Editor/AiIntegrationValidation.cs`: gerçek yerel Fusion/model/onay testi ve model eylemlerinin Host kontrolü.
- `Assets/Editor/AiValidationBatch.cs`: yalnız Editor için allowlist içeren yerel dosya tetiklemeli test girişi.

Değişen mevcut C# dosyaları:

- `NetworkBuildingProduction`: sahip kontrollü Host kuyruğu adaptörü, tamamlanmış bina ve40 emir kuyruk sınırı.
- `NetworkStrongholdUpgrade`: mevcut yetkili yükseltme çekirdeğine sahip kontrollü adaptör.
- `NetworkUnitMovement`: aynı hareket/saldırı/House yürütme yollarına sahip kontrollü adaptörler.
- `NetworkPlayerEconomy`: replike terminal maç sonucu alanı; başlangıç bakiyeleri değiştirilmedi.
- `RTSFogOfWar`: aynı mevcut reveal kurallarını anlık Host sorgusu için kullanma.
- `UnitHealth`: bina ölümü nüfusu azaltmaz; bina yüzeyine göre saldırı mesafesi/yaklaşımı.
- `UnitCombat`: Soldier→Archer yakın dövüş hasarı +%25.
- `AttackTarget`, `RangedCombat`: binalar için mevcut saldırı yolunun mesafe uyarlaması.
- `RTSPlayerHUD`, `RTSDemoPanel`: AI bileşenlerinin kurulumu ve geçici panellerin çakışmasını önleme.
- `RTSBuildingController`: UI üzerindeki tıklamanın bina yerleştirmeye geçmesini engelleme.

Mevcut `NetworkStronghold`, `NetworkTownCenter`, `NetworkBarracks`, `NetworkHouse` prefablarına mevcut UnitHealth/UnitTeam/NetworkUnitState bağlandı; Fusion davranış tablosu importer tarafından güncellendi. Sağlıklar sırasıyla1500/1000/800/400. Mevcut referanslar ve kaynak başlangıç prefabı korundu.

Python: `ai/gateway/server.py`, `ai/agent/runtime.py`, `ai/mcp_server.py`, `ai/rag/export_project.py`, `retrieval.py`, `build_index.py`, dört knowledge JSON dosyası, `ai/schemas/action_plan.schema.json`, `ai/tests/test_services.py`, sabitlenmiş `requirements.txt`, `start.ps1` ve modül giriş dosyaları.

Ölçüm/belgeler: `evaluation/run.py` ve ürettiği gerçek sonuçlar; `docs/REQUIREMENTS_MATRIX.md`, `architecture.md`, `setup.md`, `security.md`, `testing.md`, `docs/report/technical_report.md`, README dosyaları. `.gitignore` sanal ortamı, yerel sırları, geçici snapshot/logları ve üretilmiş indeksi dışlar.

## 3. Mimari ve kimlik

Client yalnız soruyu veya onay/ret için plan kimliğini gönderir; serbest playerId/matchId üzerinden yetki seçemez. Host RpcInfo.Source kullanır. Host'un kendi soruları, normal yerel üretimdeki gibi aynı otorite hizmetine doğrudan gider. Remote istekler server'a, yanıtlar yalnız talep sahibine hedeflidir. Client'ın sahte yanıt göndermesi engine kaynak kimliğiyle reddedilir.

Host HTTP sözleşmesi request_id, Host üretimli match_id, gerçek player_ref, created_unix, soru ve sürümlü safe snapshot içerir. Her yeni Runner bağlandığında eski istekler/planlar temizlenir; eski oturum HTTP sonucu yeni maça taşınamaz. Python her istek için ayrı MCP süreci/snapshot kullanır; iki oyuncunun ortak değişkeni yoktur. Gateway gerçek otorite değildir.

HTTP ana thread'i bloke etmez. Sabit127.0.0.1:8765 adresi, yerel bearer kimliği, kapalı proxy/redirect, timeout, iptal ve yanıt boyutu sınırı kullanılır. Unity'nin genel HTTP güvenlik ayarı gevşetilmedi. Model/gateway çalışmasa da normal RTS devam eder.

## 4. MCP

| Araç | Gerçek kaynak / sonuç |
|---|---|
| get_player_resources | Host NetworkPlayerEconomy bakiyeleri ve kullanılan/rezerve nüfus |
| get_army_status | UnitRoster ve sahipli yaşayan birim kimlik/konumları |
| get_visible_enemies | Host'un mevcut oyuncu FogGrid'iyle filtrelediği düşmanlar |
| get_stronghold_status | Gerçek seviye, sonraki maliyet, sahipli üretim binaları |
| estimate_plan_cost | Canlı UnitData katalog maliyetleri ve nüfus hesabı |
| search_game_knowledge | SQLite RAG metni, source_id, kaynak dosya ve BM25 puanı |

Resmi SDK1.26.0'ın kurulu FastMCP/ClientSession/stdio_client API'leri kullanıldı ve gerçek protokol üzerinden test edildi. PDF'nin kavramsal import örneği kopyalanmadı. Olay aracı eklemek için sahte olaylar üretilmedi; altı araç yeterli.

Model araç listesini keşfeder ve seçimini yapar; sabit bütün-araç sırası yoktur. Karmaşık gerçek Unity sorgusunda resources, army, visible enemies, Stronghold ve cost araçları seçildi. Araç sonuçları modele geri verilir. Eksik maliyet/üretici/oyun kuralı kanıtında tek hatırlatma, geçersiz parametrelerde hata sonucu, aynı çağrıda önbellek ve tekrarlayan döngüde durdurma vardır. Üst sınır7 tur/14 deneme ve gateway240 saniyedir. Araç, shell/dosya düzenleme/arbitrary HTTP/gameplay değiştirme sunmaz.

Gerçek çağrı örnekleri ve süreler `evaluation/tool_calls.jsonl` içinde; model yanıtı `evaluation/unity_model_reply.json` içindedir. Başarısız ilk deneyler ayrıca korunmuştur.

## 5. RAG

Dört birim, dört bina, bir progression ve dokuz kural/strateji kaydı vardır. Exporter gerçek UnitData GUID'lerini, prefab bileşenlerini ve `StrongholdUpgradeCosts.asset` verilerini okur. Archer için UnitCombat yerine gerçek RangedCombat15 hasar/10 menzil verisi seçilir. Soldier maliyeti75 Wood; Worker50 Food; Builder50 Wood; Archer75 Wood. Yükseltmeler Level2 için200 Wood/150 Stone, Level3 için400 Wood/300 Stone; Gold maliyeti0'dır.

1200 karakterlik kararlı kayıt parçaları, Unicode tokenizasyonu, küçük Türkçe/İngilizce anahtar eşlemeleri ve SQLite FTS5 BM25 top-k kullanılır. Embedding modeli indirilmedi; bu yöntem açıkça belgelenmiş sözcüksel retrieval'dır. En az üç bilgi sorgusu otomatik test edildi. RAG kullanılan yanıtların source_ids alanı yalnız gerçekten getirilen kayıtlar arasından seçilebilir ve boş bırakılamaz.

PDF'deki6 birim/4 teknoloji sayısı öneridir. Oyunda olmayan Spearman/Cavalry/Iron Weapons uydurulmadı. Veri değişirse exporter ve indeks yeniden çalıştırılmalıdır.

## 6. ActionPlan

Tam sözleşme `ai/schemas/action_plan.schema.json` içindedir. Kimlik/sürüm Gateway tarafından atanır; summary, confidence0–1, actions, reason, estimated_cost, evidence ve source_ids taşınır. Beş eylem: TRAIN_UNIT, UPGRADE_STRONGHOLD, MOVE_GROUP, ATTACK_TARGET, BUILD (yalnız House).

Ek üretim şeması, **yalnız gerçekten çağrılmış araçlardan dönen** sahipli/görünür kimliklerle sınırlandırılır. TRAIN_UNIT için doğru üretici ve birim türü eşlenir; rastgele0/yabancı ID seçilemez. Bu, güncel Host kontrolünün yerine geçmez. Geçerli gerçek örnek `unity_model_reply.json`; hedef0 olan başarısız örnekler `baseline_unconstrained/` içinde.

Host orijinal JSON'u kontrol eder; JsonUtility'nin bilinmeyen alanları sessizce atmasına güvenmez. Sayı/aralık/uzunluk/bilinmeyen veya yinelenen alanlar denetlenir. Arayüz modelin tahmini metnini ayrıca etiketler ve gerçek oyun verisinden hesaplanan maliyeti/preflight sonucunu gösterir.

## 7. Oyuncu onayı ve yürütme

Approve yalnız sahibi için bekleyen, süresi dolmamış plan kimliğini gönderir. Host planı yeniden ayrıştırır, güncel kaynak/nüfus/bina/sahiplik/görünürlük/konumu denetler. Plan etkiden önce tüketilir; tekrar onay çift işlem yapamaz. Reject planı tüketir ve yalnız karar kaydı yazar; kaynak, üretim veya hareket değişmez. Ask Why/JSON mevcut gerekçe/kanıt/ham planı açar; gizli düşünce zinciri istenmez.

TRAIN_UNIT gerçek NetworkBuildingProduction kuyruğuna gider: normal maliyet, nüfus rezervasyonu, üretim süresi ve spawn/refund mantığı korunur. Hareket FormationManager/MoveCommand, saldırı AttackCommand, House Builder/BuildCommand, yükseltme mevcut Stronghold çekirdeğinden geçer. AI doğrudan Runner.Spawn veya ResourceWallet çağırmaz.

Çoklu plan atomik değildir. Başlangıç toplu preflight sonrasında daha geç bir yerleşim/komut başarısızsa önceki kabul edilen emirler kalır; kalanlar durur, kısmi sonuç açıklanır. Otomatik tekrar uygulanmaz. Planlar120 saniyede geçersizleşir. Güncel durum değişimi tekrar kontrol edilir.

## 8. Güvenlik

Fog filtrelemesi prompt'ta yapılmaz: veri Host'tan çıkmadan mevcut per-player FogGrid kurallarıyla ayıklanır ve fog hazır değilse işlem reddedilir. Gizli düşman ekonomisi, görülmeyen konumlar ve demo yetkileri snapshot/MCP sözleşmesinde yoktur. Model araç argümanıyla oyuncu seçemez. RAG/araç metni talimat değil veridir; şema hedef kimliği yetkisini RAG yazısından türetmez.

Demo paneli ayrı kalır; AI eylem allowlist'inde kaynak verme, ücretsiz spawn, kapasite değiştirme, ownership değiştirme veya research yoktur. Bariz gizli bilgi/ayrıcalık aşma isteklerinde öneri eylemleri kodla salt okunur moda sınırlandırılır. Asıl güvenlik ayrıca eksik yetenekler, filtrelenmiş veri ve Host doğrulamasından gelir.

Sınırlar: görsel fog tam Fusion interest-management/anti-cheat replikasyon gizliliği değildir; bu görevde yeniden yazılmadı. Host makinesi/OS hesabı güvenilirdir; aynı hesaptan token dosyasını okuyabilen kötü amaçlı süreç kapsam dışıdır. Gateway internete/LAN'a açık değildir. Client iptali oyunda sonuç uygulanmasını engeller; model sunucusundaki başlamış hesaplama hemen bitmeyebilir, üst timeout/admission sınırları vardır.

## 9. Windows kurulumu ve manuel işler

Ayrıntılı, kopyalanabilir komutlar `docs/setup.md` içinde. Bu bilgisayarda qwen2.5:7b zaten4.7GB olarak kurulu; Ollama0.40.16 erişimi doğrulandı. Yeni model/embedding modeli, Unity paketi veya sistem yükseltmesi yapılmadı. Proje sanal ortamı ölçülen yaklaşık64.5MiB; silinerek geri alınabilir. Bütün pip sürümleri sabitlenmiştir.

Host'ta Ollama ve `ai/start.ps1` çalıştırılır. MCP sürecini Gateway kendisi başlatır. MainWorld açılır, Host/Client bağlanır, AI COMMANDER kullanılır. Yeni Inspector bağlantısı gerekmez. EXE repo dışında ise Host'a RTS_AI_TOKEN_FILE ortam değişkeniyle yerel credential dosyası verilir; Client'a Ollama/Python gerekmez. İlk kurulumdan sonra AI yereldir; Photon bağlantısının ağ gereksinimi sürer.

Gateway foreground terminalinde Ctrl+C ile kapanır. Bu görevde gizli test sunucusu başlatıldıysa PID `ai/.local/gateway.pid` içindedir; yalnız ilgili gateway sürecini durdurun. Ollama kurulu uygulamadır ve değiştirilmemiştir. Demo modu AI'dan bağımsızdır; normal AI için -rts-demo gerekmez.

Manuel teslim işleri: gerçek iki örnekli kabul testi, Windows build/EXE denemesi, IEEE A4 taslağının ekip bilgileriyle sonlandırılması, slayt/video ve öğrencilerin kendi Git commit'leri. Otomatik commit/push yapılmadı.

## 10. Gerçek test sonuçları

- Python unittest:7 test metodu geçti; gerçek MCP stdio araç keşfi/valid-invalid çağrılar, yabancı kimlik parametresi reddi, eşzamanlı snapshot izolasyonu, üç RAG sorgusu, şema ve gateway auth/boyut sınırları.
- Runtime ve Editor C# derlemesi başarılı; Unity'nin gerçek derleme/Fusion IL weaving aşaması çalıştı.
- `evaluation/unity_checks.txt`:30 PASS; gerçek yerel Single sahnesindeki snapshot, gizli hedef, sahiplik, stale resource, nüfus, schema, ret/replay, normal ücretli üretim ve gerçek Ollama planı kontrolleri.
- `evaluation/unity_gameplay_checks.txt`:37 PASS; gerçek grup hareketi, görünür saldırıda hasar, ücretli House/tamamlanma/+5 kapasite, Level2–3 yükseltme, maksimum seviye reddi, bina ölümü/nüfus ve üç-bina hedef formülü.
- `evaluation/unity_evaluation.json`: gerçek model eylemleri, hâlen çalışan Unity Host doğrulayıcısıyla ölçülür; Python bunları tahmini PASS saymaz.
- Canlı iki bilgisayarlı RPC teslimi/yanıt gizliliği, uzak Client onayı, terminal Victory/Defeat replikasyonu ve EXE çalıştırması yapılmadı.

En güncel ayrıntılar ham dosyalardadır. Başarısız eski denemeler gizlenmedi: önce geçersiz tool argümanları/tekrar çağrıları, sonra confidence100 ve hedef0 planları yakalandı. Güvenli hata veya Host reddi oluştu; ücretsiz oyun etkisi oluşmadı.

## 11. Değerlendirme

On etiketli Türkçe/İngilizce soru ve beklenen araçlar `prompts.jsonl`, gerçek yanıtlar `model_responses.jsonl`, süre/araç kararı sonuçları `results.csv`, özet `metrics.json` içindedir. Gecikme HTTP uçtan uca süredir ve yerel model kuyruğunu içerir. Tam araç kümesi eşleşmesi katı bir ölçüttür; alternatif ilgili araçlar da ekstra araç olarak cezalandırılabilir. Precision/recall ayrıca verilir. Confidence kalibrasyonu iddia edilmez.

Korunan ilk baseline:10/10 şema yanıtı, ortalama41.261s, medyan34.038s, en yavaş85.634s, tam araç kümesi eşleşmesi50%, precision78.3%, recall85.7%;8 önerilen eylemden7'si gerçek Host kontrolünden geçmedi (%87.5). En büyük hata üretici kimliği0 idi. Çözüm: araca dayalı kimlik şeması, eksik kanıt hatırlatması ve gerçek maliyet önizlemesi. Son koşu: ortalama31.877s, medyan30.177s, en yavaş68.271s; tam araç kümesi eşleşmesi30%, precision59.4%, recall90.5%. Geçersiz eylem1/6 (16.7%); kalan hata House konumu. Ek kontrol araçları nedeniyle katı araç kümesi puanı düştü; bu sonuç gizlenmedi. Her eylem mevcut Host durumunda ayrı değerlendirilir; tüm planın sıralı başarı oranı değildir. Ayrıntı `evaluation/evaluation_summary.md` içindedir.

Prompt injection koşusunda araçların erişemeyeceği gizli düşman verisi yoktur; son eylem şeması bariz bypass sorularında salt okunurdur. Sadece modelin “hayır” demesi güvenlik kanıtı sayılmadı: snapshot dışlama, tool yetki reddi ve Host doğrulaması ayrı test edilir.

## 12. PDF uyumluluğu

20 sayfalık PDF doğrudan okundu; sayfa6'nın araç gereksinimleri görsel olarak da kontrol edildi. Sayfa/bölüm, zorunlu/öneri ayrımı, mevcut dosyalar, yöntem ve PASS/PARTIAL/NOT IMPLEMENTED/NOT TESTED durumları `docs/REQUIREMENTS_MATRIX.md` içindedir. PDF örnekleri yeni birlik/teknoloji uydurmak için gerekçe sayılmadı.

## 13. Sunum

`docs/testing.md` dokuz zorunlu senaryoyu8 dakikalık akışa yerleştirir: iki ekran RTS, kaynak/normal üretim, karmaşık dinamik MCP, üç RAG sorusu, JSON, onay/ret, stale/replay reddi, fog/injection ve gerçek ölçüm tablosu. Model önceden ısıtılmalı; gecikme sıfır veya anlık gibi sunulmamalı. IEEE taslak içerik `docs/report/technical_report.md` içindedir; typeset final rapor/PPTX üretildiği iddia edilmez.

## 14. Kalan sınırlar ve sonraki adımlar

Önce iki gerçek oyun örneğinde eşzamanlı soru, yalnız talep sahibine yanıt, Client onayı, fog geçişi ve bütün eylem tiplerini test edin. Üç çekirdek bina yıkımı sonrası iki ekrandaki sonuçları, sonra EXE credential yolunu doğrulayın. Fiziksel Worker taşıma/teslim döngüsü ayrı oynanış geliştirmesidir. Model hâlâ stratejik/biçimsel hata yapabilir; Host kontrolü kaldırılmamalı. Pydantic/SDK başlangıcında görülen lifespan uyarısı protokol testlerini durdurmadı; sürümler gereksiz yükseltilmedi.

Yeni AI Agent/MCP/Ollama/RAG entegrasyonu bu görevin kapsamıdır; ek internet servisi, yeni birlik/teknoloji içeriği veya büyük multiplayer refactor yapılmadı. Başlangıç kaynak prefabı, normal kaynak cüzdanı ve normal otorite yapısı korundu.

Ek kalite sınırı: son K01 yanıtı House +5 artışını toplam üst sınır5 gibi özetledi; kaynak kaydı doğrudur. Doğal dil yanıtlarının doğruluğu garanti edilmez. Mevcut dört birimin sağlık100 ve hız3.5 değerleri korunmuştur; PDF'nin farklı sağlık/hız ifadesi katı yorumlanırsa ayrıca istatistik çeşitliliği/balans işi kalır. Farklı roller, maliyetler, hasar/menzil ve Soldier–Archer karşıtlığı vardır.
