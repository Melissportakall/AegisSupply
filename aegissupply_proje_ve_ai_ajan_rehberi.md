# AegisSupply — Akıllı Tedarik Zinciri ve Kriz Simülasyon Motoru

*(Agentic Supply Chain & Disruption Resolver)*

> **🤖 AI Kodlama Ajanı (Continue / Gemini) İçin Sistem Bağlamı:**
>
> Bu doküman hem geliştirici hem de projeyi birlikte inşa edeceğimiz AI kodlama ajanı için **tek doğruluk kaynağıdır (Single Source of Truth)**. Proje **public bir GitHub deposunda** geliştirilecek ve profesyonel portfolyo olarak paylaşılacaktır. Kod üretirken buradaki **güvenlik**, **yüksek verimlilik (high-throughput)** ve **ücretsiz teknoloji yığını** kurallarına kesinlikle uyulmalıdır.

---

## 1. Proje Vizyonu ve Temel Mimari Felsefesi

**AegisSupply**, yüksek hacimli üretim, e-ticaret ve lojistik ağlarında meydana gelen ani stok tükenmeleri, tedarikçi gecikmeleri veya rota kesintileri gibi operasyonel krizleri otonom olarak tespit eden ve çözüm senaryoları üreten **event-driven (olay güdümlü)** bir kurumsal karar destek motorudur.

Sistemin temel mühendislik felsefesi **Deterministic Core + Probabilistic AI** hibrit mimarisine dayanır:

1. **Kesinlikçi Çekirdek (.NET 10 - C#):** Stok düşümü, eşzamanlılık (concurrency) kontrolü, finansal limitler ve veritabanı tutarlılığı **%100 kural tabanlı C# Domain katmanı** tarafından yönetilir. Yapay zekanın stok verisini doğrudan bozmasına veya tutarsız işlem yapmasına izin verilmez.
2. **Olasılıksal Yapay Zeka (RAG & Multi-Agent):** Kriz anında alternatif tedarikçi seçimi, sözleşme ceza maddelerinin analizi ve maliyet/hız optimizasyon senaryolarının üretimi AI ajanları tarafından gerçekleştirilir. Kararlar **Human-in-the-Loop** (İnsan Onayı) mekanizması ile yönetici onayına sunulur.

---

## 2. Güvenlik ve Gizli Anahtar Yönetimi (Zero-Leak Policy)

Bu proje herkese açık (Public) GitHub deposunda barındırılacağı için **ilk satır koddan itibaren** sıkı güvenlik kuralları uygulanır:

* **Sıfır Hardcoded Secret:** Kod tabanında (`*.cs`), `appsettings.json` dosyasında veya `docker-compose.yml` içerisinde **asla** gerçek API anahtarı (Gemini API Key), veritabanı şifresi veya RabbitMQ parolası bulunmayacaktır.
* **Geliştirme Ortamı (`dotnet user-secrets` & `.env`):**
  * Tüm hassas anahtarlar .NET tarafında `dotnet user-secrets` aracılığıyla lokal makinede tutulacaktır.
  * Docker değişkenleri için `.env` dosyası kullanılacak ve `.env` dosyası `.gitignore` içerisine eklenecektir. Depoya yalnızca yer tutucu değerler içeren `.env.example` ve `appsettings.Development.json.example` dosyaları commit edilecektir.
* **OWASP & API Güvenliği:**
  * Tüm dış girdiler `FluentValidation` (veya .NET DataAnnotations) ile doğrulanacaktır.
  * SQL Injection riskine karşı ham SQL sorgularında yalnızca parametreli sorgular (`FromSqlInterpolated`) kullanılacaktır.
  * SignalR ve API uç noktaları için sıkı **CORS** politikaları ve **Rate Limiting** uygulanacaktır.

---

## 3. Yüksek Verimlilik ve Dayanıklılık Standartları (High-Throughput & Resilience)

Sistem, saniyede yüzlerce paralel sipariş altında dahi API veya Worker katmanının kilitlenmemesi, bellek sızıntısı (memory leak) yaşanmaması ve maksimum verimle (throughput) çalışması için aşağıdaki mühendislik kurallarına göre inşa edilecektir:

* **Asenkron ve Non-Blocking I/O:** Tüm veritabanı, Redis, RabbitMQ ve HTTP/AI çağrıları uçtan uca `async/await` ve `CancellationToken` ile yazılacaktır. `.Result` veya `.Wait()` gibi thread-blocking çağrılar kesinlikle yasaktır.
* **EF Core Performans Optimizasyonu:**
  * Sadece okuma (Read-Only) yapılan tüm Query işlemlerinde `.AsNoTracking()` zorunludur.
  * Yüksek trafikli stok sorgularında `DbContext` havuzlaması (`AddDbContextPool`) kullanılacaktır.
  * Paralel stok düşümlerinde satır kilitleme (Pessimistic Lock) darboğazını önlemek için **Optimistic Concurrency (`RowVersion`) + Exponential Backoff Retry** mekanizması uygulanacaktır.
* **API Yük Koruması (Backpressure & Rate Limiting):**
  * ASP.NET Core yerleşik **Rate Limiter** (`FixedWindow` / `TokenBucket`) ile aşırı yük altında API'nin çökmesi yerine kontrollü `429 Too Many Requests` yanıtı dönmesi sağlanacaktır.
  * Uzun süren AI/RAG işlemleri kesinlikle HTTP istek döngüsü (Request Pipeline) içinde yapılmayacak; `Outbox + RabbitMQ` üzerinden arka plan Worker servisine devredilecektir.
* **Worker Dayanıklılığı (Prefetch & Circuit Breaker):**
  * RabbitMQ tüketicilerinde (`DisruptionResolverWorker`) `BasicQos` (`prefetchCount`) sınırı tanımlanarak aynı anda Worker belleğine aşırı mesaj yüklenmesi engellenecektir.
  * Gemini API çağrılarında ücretsiz katman kota sınırlarına (RPM/TPM) takılmamak ve servis kesintilerinde sistemi korumak için `Microsoft.Extensions.Http.Resilience` (**Retry + Circuit Breaker + Timeout**) kullanılacaktır.

---

## 4. Teknoloji Yığını ve Donanım/Maliyet Optimizasyonu

Bu proje **Apple Silicon (M2, 16 GB RAM, kısıtlı SSD alanı)** üzerinde ve **%100 ücretsiz** araçlarla geliştirilmek üzere tasarlanmıştır:

* **Backend & Runtime:** `.NET 10` (C#), ASP.NET Core Web API, `BackgroundService` (Worker)
* **Mimari & Desenler:** Clean Architecture, Domain-Driven Design (DDD), CQRS (`MediatR`), Outbox Pattern, Optimistic Concurrency, Cache-Aside Pattern
* **Veritabanı & Mekansal/Vektör Analiz:** `PostgreSQL 17` + `PostGIS` (Coğrafi mesafe/rota analizi) + `pgvector` (Sözleşme maddeleri için semantik vektör araması)
  * *Altyapı Notu:* Mevcut **Docker Desktop** üzerinde hem PostGIS hem pgvector eklentilerini ve Apple Silicon (`arm64`) desteğini sağlayan PostgreSQL 17 imajı kullanılmaktadır. `docker-compose.yml`, `ruxwez/postgres` imajını değişmez OCI manifest-list digest'ine sabitler; Docker Hub'da bu digest için `amd64` ve `arm64` manifestleri yayımlanmıştır. İmaj kaynağı [ruxwez/postgres](https://github.com/ruxwez/postgres) projesidir. Digest sabitleme etikete sonradan farklı içerik atanmasını engeller, ancak üçüncü taraf imajın kodunu bağımsız olarak denetlemiş olduğumuz anlamına gelmez. Başlangıçta belirtilen `imresamu/postgis-pgvector` imajı Docker Hub'dan erişilebilir olmadığından bu alternatif seçilmiştir.
* **ORM & Veri Erişimi:** Entity Framework Core (`NetTopologySuite`, `Pgvector.EntityFrameworkCore`, `SaveChangesInterceptor`)
* **Mesajlaşma & Önbellekleme:** `RabbitMQ` (Asenkron olay akışı), `Redis` / `Valkey` (Distributed Lock ve sık sorgulanan stok önbelleği)
* **AI Orkestrasyonu & LLM (Sıfır Disk / Sıfır Maliyet):**
  * **Kütüphane:** `Microsoft.Extensions.AI`
  * **Sağlayıcı:** **Google AI Studio (Gemini API - Free Tier)**. Bilgisayarda SSD ve RAM tasarrufu sağlamak amacıyla lokal Ollama yerine doğrudan bulut tabanlı ücretsiz Gemini modelleri kullanılacaktır:
    * *Chat / Structured JSON Üretimi:* `gemini-3.8-flash`
    * *Vektör Gömme (Embedding):* `gemini-embedding-001` (768 boyutlu vektör)
  * Ücretsiz katman erişimi ve kota sınırları Google tarafından değiştirilebilir; anahtar uygulama ayarlarına veya kaynak koduna yazılmaz.
* **PDF Ayrıştırma (RAG için):** `PdfPig` NuGet paketi (`UglyToad.PdfPig` namespace'i)
* **Gerçek Zamanlı İletişim & Dayanıklılık:** `SignalR` (Canlı kriz bildirimleri), `Microsoft.Extensions.Http.Resilience` (Polly)
* **Test & Yük Simülasyonu:** `xUnit`, `Testcontainers`, `NBomber`

---

## 5. Klasör ve Çözüm Yapısı (Clean Architecture)

```text
AegisSupply/
├── .gitignore                      # .env, bin/, obj/, .vs/, user-secrets hariç tutma kuralları
├── .env.example                    # Örnek ortam değişkenleri şablonu (Şifresiz)
├── docker-compose.yml              # PostgreSQL (PostGIS+pgvector), RabbitMQ, Redis
├── AegisSupply.slnx                # .NET 10 Solution Dosyası
├── docs/                           # Mimari diyagramlar ve Performans/Benchmark raporları
├── tests/
│   ├── AegisSupply.Domain.Tests/   # Domain iş kuralları için xUnit testleri
│   └── AegisSupply.Infrastructure.Tests/ # Sözleşme ingestion altyapısı testleri
└── src/
    ├── AegisSupply.Domain/         # Entity'ler, Value Object'ler, Domain Events, Repository Arayüzleri
    ├── AegisSupply.Application/    # CQRS Command/Query, Validator'lar, AI Ajan Arayüzleri, İş Kuralları
    ├── AegisSupply.Infrastructure/ # EF Core DbContextPool, PostGIS/pgvector sorguları, Outbox, RabbitMQ, Gemini Client
    ├── AegisSupply.Api/            # REST Controller'lar, Rate Limiter, SignalR Hub, Exception Handler
    └── AegisSupply.Worker/         # OutboxPublisherWorker, DisruptionResolverWorker (BackgroundService)
```

### Yerel geliştirme ortamını başlatma

Makinede `.NET 10 SDK` kurulu olmalıdır. Depodaki `global.json`, kurulu en güncel .NET 10 SDK özellik bandını seçer. `.env.example` dosyasını `.env` olarak kopyalayın, yer tutucu parolaları yerel değerlerle değiştirin ve altyapıyı başlatın. PostgreSQL, RabbitMQ ve Redis host portları yalnızca `127.0.0.1` üzerinden yayımlanır; bu nedenle aynı makinede çalışan API/Worker erişebilir, ağdaki diğer makineler bu portlara erişemez. `5433` portu doluysa `.env` içindeki `POSTGRES_PORT` değerini boş bir porta (bu makinede `5436`) alın ve aşağıdaki bağlantı dizesindeki portu da eşleştirin:

```bash
cp .env.example .env
docker compose up -d
dotnet user-secrets set --project src/AegisSupply.Api "ConnectionStrings:AegisSupply" "Host=localhost;Port=5436;Database=aegissupply;Username=aegissupply;Password=YOUR_LOCAL_POSTGRES_PASSWORD"
dotnet user-secrets set --project src/AegisSupply.Api "Gemini:ApiKey" "YOUR_GEMINI_API_KEY"
dotnet run --project src/AegisSupply.Api
```

API, Development ortamında veritabanı şemasını oluşturur ve başlangıç verilerini (8 depo, 50 ürün, 12 tedarikçi ve depo/ürün stokları) ekler. OpenAPI belgesi `http://localhost:5018/openapi/v1.json` adresinde sunulur. Worker için veritabanı ve RabbitMQ ayarlarını `dotnet user-secrets` ile ekleyip Worker'ı ayrı terminalde çalıştırın:

```bash
dotnet user-secrets set --project src/AegisSupply.Worker "ConnectionStrings:AegisSupply" "Host=localhost;Port=5436;Database=aegissupply;Username=aegissupply;Password=YOUR_LOCAL_POSTGRES_PASSWORD"
dotnet user-secrets set --project src/AegisSupply.Worker "RabbitMQ:HostName" "localhost"
dotnet user-secrets set --project src/AegisSupply.Worker "RabbitMQ:Port" "5672"
dotnet user-secrets set --project src/AegisSupply.Worker "RabbitMQ:UserName" "YOUR_LOCAL_RABBITMQ_USER"
dotnet user-secrets set --project src/AegisSupply.Worker "RabbitMQ:Password" "YOUR_LOCAL_RABBITMQ_PASSWORD"
dotnet user-secrets set --project src/AegisSupply.Worker "Gemini:ApiKey" "YOUR_GEMINI_API_KEY"
dotnet run --project src/AegisSupply.Worker
```

API ve Worker farklı `UserSecretsId` kullandığından Gemini anahtarını her iki projeye de ekleyin. Worker, anahtar yapılandırılmadan başlatılmaz. Gemini HTTP hattı Circuit Breaker ve timeout kullanır; Gemini'nin POST istekleri otomatik yeniden denenmez, böylece zaman aşımında yinelenen ücretli/kotalı çağrı riski azaltılır. Model `CONTINUATION` yanıtı verirse SDK en fazla bir ek chat isteğiyle devam eder; bu retry değildir ve ek kota kullanabilir. Proposal chat isteklerinde Gemini 3.8 Flash `thinkingLevel=LOW` kullanılır: `maxOutputTokens` düşünme tokenlarını da kapsadığından varsayılan orta düşünme seviyesi JSON yanıtını kesebildi. Bu ayar latency/token tüketimini azaltmayı hedefler; öneri kalitesi sentetik ve gerçekçi verilerle ayrıca değerlendirilmelidir. Sözleşme ingestion yalnızca `.txt` ve metin içeren `.pdf` dosyalarını kabul eder; dosya boyutu 15 MB, çıkarılan metin 1.000.000 karakterle sınırlıdır.

#### Faz 3 yerel sözleşme ve RAG testi

Kimlik doğrulaması olmayan API'ye herkese açık sözleşme yükleme endpoint'i eklemeyin. Yerel deneme için ayrı test aracını kullanın. Araç, Worker'ın User Secrets ayarlarını paylaşır ve yalnızca depoda bulunan kurmaca test sözleşmesini içe aktarır:

```bash
dotnet run --project tools/AegisSupply.LocalTestRunner -- list-suppliers
dotnet run --project tools/AegisSupply.LocalTestRunner -- ingest-sample SUPPLIER_ID
dotnet run --project tools/AegisSupply.LocalTestRunner -- search SUPPLIER_ID "emergency delivery surcharge"
dotnet run --project tools/AegisSupply.LocalTestRunner -- generate-sample-proposal --confirm-gemini
dotnet run --project tools/AegisSupply.LocalTestRunner -- generate-sample-proposal --confirm-gemini --capture
dotnet run --project tools/AegisSupply.LocalTestRunner -- diagnose-proposal-output --confirm-gemini
dotnet run --project tools/AegisSupply.LocalTestRunner -- diagnose-proposal-chat --confirm-gemini CAPTURE_FILE
```

`SUPPLIER_ID` yerine listelenen ve mevcut sözleşme chunk sayısı sıfır olan bir tedarikçinin GUID'ini kullanın. İçe aktarma ve arama Gemini embedding API çağrıları yapar; `.env` veya özel sözleşme içeriğini sohbete/depoya eklemeyin. Canlı proposal testi ayrı ve kontrollü bir adım olarak yapılmalıdır.

Örnek proposal komutu `--confirm-gemini` olmadan çalışmaz. Komut sabit bir sentetik kesinti kaydı kullanır; stok veya sipariş miktarını değiştirmez. Tamamlanmış üç proposal varsa tekrar çağrı yapmaz.

`generate-sample-proposal` komutuna isteğe bağlı `--capture` eklenirse embedding isteği/vektör boyutları, clause retrieval sonucu, chat prompt'u/JSON şeması, HTTP istek gövdesi ve yanıtı, SDK yanıtı ve token metadatası `.local-diagnostics/` altındaki yerel JSON dosyasına kaydedilir. API anahtarı içerebilecek HTTP header'ları ve URL query değerleri kaydedilmez. Dosya sözleşme ve tedarikçi metni içerebilir; depoya eklemeyin veya paylaşmayın. Tam capture modu embedding ve chat için canlı Gemini çağrıları yapar.

`diagnose-proposal-output` komutu da açık onay gerektirir; tek bir kısa sentetik chat isteği gönderir, yanıt metnini yerel terminalde gösterir ve veritabanını değiştirmez. `diagnose-proposal-chat`, önceki capture dosyasındaki aynı tam chat isteğini embedding ve veritabanı aramasını tekrarlamadan gönderir; tek bir chat isteği yapar ve yeni capture kaydına ham HTTP/SDK sonuçlarını yazar. Bu komutlar normal proposal üretiminin yerine geçmez.

Sözleşme metinleri embedding ve öneri üretimi için Google Gemini API'ye gönderilir. Gerçek sözleşmeleri yüklemeden önce kuruluşunuzun veri paylaşım politikalarını ve Google AI Studio koşullarını doğrulayın.

`.env` içindeki `POSTGRES_PORT` veya RabbitMQ portlarını değiştirdiyseniz user-secrets bağlantı ayarlarını da eşleştirin. `EnsureCreated` mevcut şemayı güncellemez; Faz 1'den kalma veritabanı kullanılıyorsa yeni bir yerel geliştirme veritabanı kullanın veya veriyi yedekleyip kontrollü biçimde yenileyin. Kalıcı Docker volume'ünü yedek almadan silmeyin. Üretim dağıtımından önce EF Core migration akışına geçilmelidir.

Stok kritik eşiğin altına indiğinde Domain event, stok/sipariş değişiklikleriyle aynı `SaveChanges` transaction'ında `DisruptionEvents`, `OutboxMessages` ve `AuditLogs` kayıtlarına dönüştürülür. `OutboxPublisherWorker`, PostgreSQL'de `FOR UPDATE SKIP LOCKED` ile 50'lik batch'ler talep eder ve RabbitMQ publisher confirms ile mesajları yollar. Teslimat at-least-once olduğundan consumer tekrar teslimlere dayanıklı tutulur; başarısız tüketimler quorum kuyruğunun teslim sınırından sonra `disruption.dead` kuyruğuna yönlendirilir. `DisruptionResolverWorker`, `BasicQos` prefetch sınırıyla olayları tüketir ve PostGIS geography `ST_Distance` üzerinden metre cinsinden en yakın stoklu depo/tedarikçi adaylarını hesaplar.

---

## 6. Çekirdek Veritabanı Şeması

* **`Warehouses`:** `Id`, `Name`, `Location` (`Point` - SRID 4326), `Capacity`
* **`Products`:** `Id`, `SKU`, `Name`, `UnitPrice`, `CriticalStockLevel`
* **`WarehouseStocks`:** `Id`, `WarehouseId`, `ProductId`, `Quantity`, `RowVersion` (Optimistic Concurrency Token)
* **`Suppliers`:** `Id`, `Name`, `Location` (`Point` - SRID 4326), `ReliabilityScore`, `LeadTimeDays`
* **`SupplierContractChunks`:** `Id`, `SupplierId`, `ClauseText`, `Embedding` (`Vector(768)`)
* **`DisruptionEvents`:** `Id`, `WarehouseId`, `ProductId`, `DisruptionType`, `Status` (`Detected`, `ProposalsReady`, `Resolved`), `CreatedAt`
* **`ResolutionProposals`:** `Id`, `DisruptionEventId`, `StrategyType` (`Fastest`, `Cheapest`, `Balanced`), `EstimatedCost`, `EstimatedHours`, `Reasoning`, `IsApproved`
* **`OutboxMessages` & `AuditLogs`:** Güvenilir mesaj iletimi ve `SaveChangesInterceptor` ile otomatik tutulan denetim kayıtları.

---

## 7. Uçtan Uca Sistem Akışı (System Workflow)

1. **Yüksek Eşzamanlılıklı Sipariş (`POST /api/orders`):**
   * Sisteme paralel siparişler gelir. Rate Limiter ve Input Validation katmanından geçen istekler, EF Core Optimistic Concurrency (`RowVersion`) ile işlenir; aynı ürünün negatif stoğa düşmesi engellenir.
2. **Kriz Tespiti & Outbox Pattern:**
   * Bir depodaki ürün stoğu `CriticalStockLevel` altına düştüğünde Domain katmanı `SupplyDisruptionDetectedEvent` fırlatır.
   * `SaveChangesInterceptor`, bu olayı aynı veritabanı transaction'ı içinde `OutboxMessages` tablosuna yazar.
3. **Olay İletimi (RabbitMQ):**
   * `OutboxPublisherWorker`, işlenmemiş kayıtları toplu (batch) olarak okur ve RabbitMQ kuyruğuna yayınlar.
4. **Mekansal Analiz (PostGIS) & Sözleşme Denetimi (RAG / pgvector):**
   * `DisruptionResolverWorker` kontrollü eşzamanlılıkla (QoS prefetch) mesajı tüketir.
   * **PostGIS:** Kriz yaşanan depoya en yakın alternatif depoları ve tedarikçileri `ST_Distance` ile bulur.
   * **RAG (pgvector):** Aday tedarikçilerin sözleşme maddelerinde kosinüs uzaklığıyla semantik arama yaparak acil teslimat ek ücreti ve gecikme cezası kurallarını getirir.
5. **AI Senaryo Üretimi (`Microsoft.Extensions.AI` + Gemini):**
   * Toplanan stok, mesafe ve sözleşme verileri Resilience (Retry + Circuit Breaker) korumalı Gemini API istemcisine gönderilir. Ajan, **Structured Output (JSON)** formatında 3 kurtarma planı üretir:
     * **Fastest:** Yayınlanmış teslim süresi ve mesafeyi önceler.
     * **Cheapest:** Mevcut ürün birim fiyatı ve sözleşmede bulunan ücret koşullarını dikkate alır.
     * **Balanced:** Teslim süresi, mesafe, tedarikçi güvenilirliği ve sözleşme koşullarını dengeler.
   * Maliyet tahmini C# Domain katmanında eksik stok miktarı × ürün birim fiyatı olarak hesaplanır; AI tahmini doğrudan stok veya finansal kayda uygulanmaz. Tedarikçi/taşıma ek ücretleri bu temel tahmine dahil değildir.
6. **Canlı Bildirim ve İnsan Onayı (`SignalR`):**
   * Senaryolar kaydedilir ve `SignalR` ile yönetici ekranına bildirilir. Yönetici `POST /api/disruptions/{id}/approve` ile seçtiği senaryoyu onaylar.

---

## 8. Adım Adım Geliştirme Yol Haritası

Kodlama ajanına (Continue) her adımda yalnızca ilgili fazın görevini vererek ilerleyin:

### Faz 1: Güvenli Altyapı, Docker ve Yüksek Eşzamanlılıklı Veri Tutarlılığı
* [x] **Adım 1.1:** `.gitignore`, `.env.example`, `.NET 10` Clean Architecture çözümünü (`Domain`, `Application`, `Infrastructure`, `Api`, `Worker`) ve proje referanslarını oluştur.
* [x] **Adım 1.2:** Şifreleri `.env` dosyasından okuyan `docker-compose.yml` dosyasını oluştur (`PostgreSQL` + `PostGIS` + `pgvector`, `RabbitMQ`, `Redis`). *Not: Mevcut Postgres konteyneri varsa port çakışmasını önlemek için `5433:5432` portunu kullan.*
* [x] **Adım 1.3:** `Domain` entity'lerini, `NetTopologySuite` (`Point`) ve `Pgvector` tiplerini, `AddDbContextPool` yapılandırmasını ve başlangıç **Seed Data** (8 depo, 50 ürün, 12 tedarikçi) servisini yaz.
* [x] **Adım 1.4:** Global Exception Handler, saniyede 100 token kapasiteli Token Bucket Rate Limiter, DataAnnotations ve `RowVersion` + jitter'lı exponential backoff retry policy ile yüksek eşzamanlılıklı sipariş oluşturma (`POST /api/orders`) akışını kodla.

### Faz 2: Event-Driven Mimari, Outbox ve PostGIS Sorguları
* [x] **Adım 2.1:** Stok kritik seviyenin altına düştüğünde `SupplyDisruptionDetectedEvent` üreten Domain mantığını ve olayı `OutboxMessages` tablosuna kaydeden EF Core `SaveChangesInterceptor` sınıfını yaz (`AuditLog` kaydı dahil).
* [x] **Adım 2.2:** `OutboxMessages` tablosunu toplu (batch) okuyup `RabbitMQ`'ya ileten yüksek verimli arka plan servisini (`OutboxPublisherWorker`) kodla.
* [x] **Adım 2.3:** RabbitMQ'dan `BasicQos` korumasıyla kriz olayını dinleyen `DisruptionResolverWorker` servisini ve `PostGIS` (`ST_Distance` + `.AsNoTracking()`) kullanarak en yakın tedarikçi/depo adaylarını hesaplayan mekansal analiz servisini yaz.

### Faz 3: Ücretsiz RAG (Gemini + pgvector) ve Multi-Agent Karar Motoru
* [x] **Adım 3.1:** `Microsoft.Extensions.AI` ve `Microsoft.Extensions.Http.Resilience` (Retry + Circuit Breaker) kullanarak **Google AI Studio (Gemini API)** bağlantısını (`IChatClient` ve `IEmbeddingGenerator`) yapılandır. API anahtarını yalnızca `dotnet user-secrets` üzerinden oku.
* [x] **Adım 3.2:** Tedarikçi sözleşmelerini (`PdfPig` ile PDF veya düz metin) parçalayıp Gemini Embedding modeli ile vektöre çeviren ve `SupplierContractChunks` tablosuna kaydeden RAG ingestion servisini yaz.
* [x] **Adım 3.3:** PostGIS mesafe sonuçları ile `pgvector` kosinüs benzerliği (Cosine Distance) sonuçlarını birleştirip Gemini'den Fastest, Cheapest ve Balanced senaryolarını kesin JSON şemasında üreten; doğrulanan sonuçları `ResolutionProposals` tablosuna ve durum geçişini veritabanı transaction'ına kaydeden AI servisini yaz.

### Faz 4: Canlı Bildirim (SignalR), Onay Akışı ve Performans/Yük Simülasyonu
* [ ] **Adım 4.1:** Üretilen senaryoları anlık yayınlayan `DisruptionHub` (SignalR) yapısını ve yönetici onay endpoint'ini (`POST /api/disruptions/{id}/approve`) oluştur.
* [ ] **Adım 4.2:** Kriz anını ve AI önerilerini canlı izlemek için tek dosyalık hafif bir test arayüzü (`wwwroot/index.html`) ekle.
* [ ] **Adım 4.3:** `NBomber` ile sisteme saniyede 100+ paralel sipariş göndererek API dayanıklılığını ve uçtan uca kriz çözüm süresini ölç; sonuçları `docs/PERFORMANCE_BENCHMARK.md` dosyasına kaydet.

---

## 9. AI Kodlama Ajanı (Continue) İçin Çalışma Kuralları

1. **Tek Seferde Tek Adım:** Kod üretirken tüm projeyi tek seferde yazmaya çalışma; yukarıdaki yol haritasındaki sırayı takip et (Örn: *"Adım 1.1 ve 1.2'yi uygula"*).
2. **Sıfır Secret İhlali:** Hiçbir dosyaya gerçek şifre, token veya API anahtarı yazma. Bağlantı dizeleri ve anahtarlar için her zaman `Environment Variables`, `.env` veya `dotnet user-secrets` mekanizmalarını kurgula.
3. **Yüksek Performans Kodlama Standardı:** Tüm I/O işlemlerinde `async/await` + `CancellationToken` kullan; okuma sorgularında `.AsNoTracking()` ekle; ağır işleri HTTP isteği içinde bekletmek yerine kuyruğa (`Outbox/RabbitMQ`) devret.
4. **Disk ve Bellek Dostu Yaklaşım:** Gereksiz ağır NuGet paketleri ekleme. AI işlemleri için lokal model indirme; her zaman `UserSecrets` üzerinden okunan Gemini API anahtarını kullan.
5. **Kesinlikçi Çekirdek Kuralı:** Finansal hesaplamalar ve stok güncellemeleri her zaman C# Domain katmanında ve veritabanı transaction'ı içinde yapılmalıdır; LLM çıktıları doğrudan veritabanı stoklarına uygulanmaz, önce `ResolutionProposals` tablosuna kaydedilir.