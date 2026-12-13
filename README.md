# AegisSupply

[🇬🇧 English](#english) | [🇹🇷 Türkçe](#turkce)

---

## <a id="english"></a>🇬🇧 English

**AegisSupply** is an event-driven supply-chain disruption decision-support backend built with **.NET 10**. When warehouse inventory drops below a critical threshold, the system reliably captures the domain event via the **Transactional Outbox Pattern**, publishes it through **RabbitMQ**, locates nearby alternative suppliers using **PostGIS**, retrieves relevant contract clauses via **pgvector**, and orchestrates an auditable **Hybrid AI Agent (`Microsoft.Extensions.AI` + Gemini Tool Calling)** with deterministic C# guardrails to generate structured recovery recommendations (`Fastest`, `Cheapest`, `Balanced`) for **Human-in-the-Loop (HITL)** approval.

### 🛠️ Tech Stack & Architectural Patterns

| Layer | Technologies & Patterns |
|---|---|
| **Core & Architecture** | `.NET 10`, `ASP.NET Core Web API`, `Background Worker Services`, `Clean Architecture`, `Domain-Driven Design (DDD)` |
| **Data & Spatial / Vector Search** | `PostgreSQL`, `Entity Framework Core`, `PostGIS` (spatial candidate filtering), `pgvector` (768-dim semantic contract search) |
| **Messaging & Resilience** | `RabbitMQ`, `Transactional Outbox Pattern` (`SaveChangesInterceptor`), `Polly` (bounded HTTP retry & timeout resilience) |
| **AI & Agentic Orchestration** | `Microsoft.Extensions.AI` (`IChatClient`, `UseFunctionInvocation`, `AIFunctionFactory`), `Gemini 3.5 Flash-Lite` (Tool Calling & Structured JSON), `Gemini Embedding 001` |
| **Testing & Evaluation** | `xUnit` (19/19 domain & infrastructure tests), `LocalTestRunner` (15-scenario synthetic benchmark & offline HTML report viewer) |

### 🏗️ System & Hybrid AI Agent Architecture

```mermaid
flowchart LR
    subgraph Core["1. Event-Driven Core (.NET 10 + DDD)"]
        API["POST /api/orders"] --> Domain["WarehouseStock.Decrease()"]
        Domain -- "Stock < CriticalLevel" --> Outbox["OutboxMessages Table<br/>(EF Core Interceptor)"]
        Outbox --> Pub["OutboxPublisherWorker"]
        Pub --> RMQ(("RabbitMQ"))
    end

    subgraph Worker["2. Disruption Resolution & Hybrid AI"]
        RMQ --> Consumer["DisruptionResolverWorker"]
        Consumer --> PostGIS[("PostgreSQL + PostGIS<br/>Nearby Candidates")]
        Consumer --> PgVec[("pgvector<br/>Semantic Contract Clauses")]
        Consumer --> Guardrail{"Deterministic C# Guardrails<br/>(Capacity, MOQ, Landed Cost)"}
        Guardrail <--> MEAI["Microsoft.Extensions.AI<br/>(FunctionInvokingChatClient)"]
        MEAI <--> Gemini["Gemini 3.5 Flash-Lite<br/>(Read-Only Tool Loop)"]
    end

    subgraph HITL["3. Human-in-the-Loop"]
        Guardrail --> Proposals["Structured Recommendations<br/>(Fastest / Cheapest / Balanced)"]
        Proposals --> Human(["Human Operator Review<br/>(No Autonomous Purchasing)"])
    end
```

### 📊 AI Tool-Calling Benchmark (15 Synthetic Disruption Scenarios)

To rigorously evaluate LLM decision quality without inventing production supplier quotes, `LocalTestRunner` runs a reproducible **15-scenario, 45-recommendation benchmark** covering capacity shortfalls, high Minimum Order Quantities (MOQ), hidden handling fees, delivery deadlines/penalties, reliability trade-offs, force-majeure exceptions, and cancellation charges.

- **Deterministic Baseline vs. Hybrid Agent:** A pure C# selector computes the deterministic baseline over the same synthetic fixture. Baseline agreement is reported separately from model accuracy, while contract-risk awareness is measured against hidden answer-key risk tags (`IsMaterialRisk`) never exposed to the LLM.
- **Read-Only Agent Tools:** `GetSupplierInventoryAndPricing`, `SearchContractClauses`, and `CalculateLogisticsDistance` (straight-line spatial context).

| Measurement | Result (15 Scenarios / 45 Recommendations) |
|---|---|
| **Model & Orchestration** | `gemini-3.5-flash-lite` via `Microsoft.Extensions.AI` (`UseFunctionInvocation` + Structured Output) |
| **Coverage** | **15 / 15** scenarios completed (**45** strategy recommendations) |
| **Baseline Agreement** | **77.8%** (35 / 45 recommendations matched deterministic C# selector) |
| **Capacity / MOQ Feasibility** | **91.1%** (41 / 45 recommendations) |
| **Valid Selected-Supplier Clause IDs** | **95.6%** (43 / 45 recommendations grounded in valid contract IDs) |
| **Material-Risk Clause Coverage** | **72.7%** of hidden contractual risks surfaced in `RiskNotes` |
| **Delivery Deadline Met** | **70.8%** across time-constrained scenarios |
| **Tool & Provider Efficiency** | Avg **13.0 tool calls** / **5.9 provider requests** per scenario |
| **Latency & Token Usage** | Avg **11,278 ms** (~11.3 s) per scenario \| **125,349** input / **19,954** output tokens |

### 💡 Key Engineering Findings (Why Hybrid Guardrails Matter)

1. **Why Pure LLM Selection Is Insufficient (91.1% vs. 100% Feasibility):** Across 45 selections, the agent achieved **91.1%** capacity/MOQ feasibility. In 4 edge-case recommendations (Scenarios 02, 03, 08, and 09 `Cheapest`), the model correctly noted the inventory deficit in its free-text `Reasoning` trace (`19 < 20` or `17 < 18`) yet still emitted the lowest-price ineligible supplier GUID in the structured JSON output. This empirically proves why production systems must wrap LLM outputs in **deterministic C# capacity, MOQ, and cost guardrails**.
2. **Evidence-Grounded Risk Extraction:** The agent cited valid supplier clause IDs in **95.6%** of recommendations and surfaced hidden contractual traps (order-processing fees, late penalties, restocking charges) in **72.7%** of applicable cases.
3. **Production Resilience & Quota Engineering:** Early runs encountered `MAX_TOKENS` truncation from default thinking budgets, 60-second HTTP timeouts, 15 RPM rate limits (HTTP 429), and transient demand spikes (HTTP 503). Enforcing `thinkingLevel=LOW`, a fixed three-property JSON schema, per-scenario JSON checkpointing, inter-scenario pacing, and bounded retries enabled all 15 scenarios to complete reliably.

### 🚀 Running the Project & Benchmark

```bash
# 1. Run domain & infrastructure unit tests
dotnet test AegisSupply.slnx

# 2. Preview the 15-scenario deterministic C# baseline (offline, zero API quota)
dotnet run --project tools/AegisSupply.LocalTestRunner -- preview-synthetic-agent-benchmark

# 3. Smoke-test a single scenario with Gemini tool calling
env Gemini__Http__AttemptTimeoutSeconds=120 Gemini__Http__TotalRequestTimeoutSeconds=150 \
  dotnet run --project tools/AegisSupply.LocalTestRunner -- run-synthetic-agent-benchmark --confirm-gemini --scenario 1

# 4. Run the full 15-scenario live Gemini benchmark
env Gemini__Http__AttemptTimeoutSeconds=120 Gemini__Http__TotalRequestTimeoutSeconds=150 \
  dotnet run --project tools/AegisSupply.LocalTestRunner -- run-synthetic-agent-benchmark --confirm-gemini

# 5. Open the latest saved benchmark report in the interactive offline HTML dashboard
dotnet run --project tools/AegisSupply.LocalTestRunner -- view-synthetic-agent-benchmark
```

### 📚 Documentation & Roadmap

- **Diagnostic & Engineering Log:** See [`docs/gemini-proposal-flow.md`](./docs/gemini-proposal-flow.md) for HTTP capture analysis, `MAX_TOKENS` vs. `thinkingLevel=LOW` A/B benchmarks, and prompt contracts.
- **Setup & Service Commands:** See [`aegissupply_proje_ve_ai_ajan_rehberi.md`](./aegissupply_proje_ve_ai_ajan_rehberi.md).
- **Next Production Phase:** Extending the relational schema with live `SupplierOffer` and routing/ETA tables to wire the validated tool-calling harness directly into `ResolutionProposalService` alongside an operator approval endpoint (`POST /api/proposals/{id}/approve`).

---

## <a id="turkce"></a>🇹🇷 Türkçe

**AegisSupply**, **.NET 10** ile geliştirilmiş olay güdümlü (event-driven) bir tedarik zinciri kesinti yönetimi ve karar destek arka ucudur (backend). Depo stoğu kritik eşiğin altına düştüğünde sistem; domain olayını **Transactional Outbox Pattern** ile güvenli şekilde yakalar, **RabbitMQ** üzerinden dağıtır, **PostGIS** ile coğrafi olarak yakın alternatif tedarikçileri bulur, **pgvector** ile ilgili sözleşme maddelerini semantik olarak getirir ve deterministik C# kurallarıyla korunan **Hibrit Yapay Zekâ Ajanı (`Microsoft.Extensions.AI` + Gemini Tool Calling)** aracılığıyla **İnsan Onaylı (Human-in-the-Loop)** yapılandırılmış çözüm önerileri (`Fastest`, `Cheapest`, `Balanced`) üretir.

### 🛠️ Teknoloji Yığını ve Mimari Yaklaşımlar

| Katman | Kullanılan Teknolojiler ve Desenler |
|---|---|
| **Çekirdek & Mimari** | `.NET 10`, `ASP.NET Core Web API`, `Background Worker Services`, `Clean Architecture`, `Domain-Driven Design (DDD)` |
| **Veritabanı & Mekânsal / Vektör Arama** | `PostgreSQL`, `Entity Framework Core`, `PostGIS` (mekânsal aday filtreleme), `pgvector` (768 boyutlu semantik sözleşme araması) |
| **Mesajlaşma & Dayanıklılık** | `RabbitMQ`, `Transactional Outbox Pattern` (`SaveChangesInterceptor`), `Polly` (sınırlı HTTP retry ve zaman aşımı yönetimi) |
| **Yapay Zekâ & Ajan Orkestrasyonu** | `Microsoft.Extensions.AI` (`IChatClient`, `UseFunctionInvocation`, `AIFunctionFactory`), `Gemini 3.5 Flash-Lite` (Tool Calling & Structured JSON), `Gemini Embedding 001` |
| **Test & Değerlendirme** | `xUnit` (19/19 domain ve altyapı testi), `LocalTestRunner` (15 senaryoluk sentetik benchmark ve çevrimdışı HTML rapor görüntüleyici) |

### 📊 Yapay Zekâ Araç Çağrısı (Tool-Calling) Benchmark Sonuçları

Üretim veritabanında olmayan tedarikçi tekliflerini uydurmadan ajan karar kalitesini bilimsel olarak ölçmek amacıyla `LocalTestRunner` içerisinde kapasite dar boğazları, yüksek minimum sipariş miktarları (MOQ), gizli işlem ücretleri, teslimat cezaları, mücbir sebep istisnaları ve iptal bedellerini içeren **15 senaryoluk (45 öneri) sabit tohumlu (fixed-seed) benchmark** geliştirilmiştir.

| Metrik | Sonuç (15 Senaryo / 45 Öneri) |
|---|---|
| **Model & Orkestrasyon** | `gemini-3.5-flash-lite` (`Microsoft.Extensions.AI` Function Calling + Structured Output) |
| **Kapsam** | **15 / 15** senaryo tamamlandı (**45** strateji önerisi) |
| **Deterministik Baseline Eşleşmesi** | **%77,8** (35 / 45 öneri C# kural motoruyla birebir örtüştü) |
| **Kapasite / MOQ Uygunluğu** | **%91,1** (41 / 45 öneri stok ve MOQ kısıtlarını sağladı) |
| **Geçerli Sözleşme Madde Atfı** | **%95,6** (43 / 45 öneride seçilen tedarikçiye ait gerçek madde ID'si kullanıldı) |
| **Kritik Risk Maddesi Yakalama** | **%72,7** (Gizli ceza ve ek ücret maddelerinin `RiskNotes` içinde raporlanması) |
| **Teslimat Termini Uyumu** | **%70,8** (Zaman kısıtlı senaryolarda teslimat süresinin karşılanması) |
| **Araç & İstek Verimliliği** | Senaryo başına ortalama **13,0 tool call** / **5,9 LLM isteği** |
| **Gecikme & Token Kullanımı** | Senaryo başına ortalama **11.278 ms** (~11,3 sn) \| **125.349** input / **19.954** output token |

### 💡 Temel Mühendislik Çıkarımları

1. **Saf LLM Kararları Neden Tek Başına Yeterli Değildir? (%91,1 Kapasite Uygunluğu):** 45 strateji önerisinin 41'i kapasite/MOQ kısıtlarını sağladı. Kalan 4 uç senaryoda (Senaryo 02, 03, 08 ve 09 `Cheapest`) model serbest metin gerekçesinde (`Reasoning`) stok eksikliğini doğru tespit etmesine rağmen (`19 < 20`), yapılandırılmış JSON çıktısında en ucuz fakat yetersiz stoklu tedarikçinin GUID'ini döndürdü. Bu bulgu, üretim sistemlerinde LLM çıktılarının mutlaka **deterministik C# kapasite, MOQ ve maliyet doğrulama katmanıyla (Guardrail)** sarmalanması gerektiğini ampirik olarak kanıtlamaktadır.
2. **Kanıta Dayalı Sözleşme Analizi:** Ajan, önerilerin **%95,6**'sında seçilen tedarikçiye ait geçerli sözleşme maddelerine atıfta bulunmuş ve gizli risk maddelerinin **%72,7**'sini tespit etmiştir.
3. **Kota ve Dayanıklılık Mühendisliği:** İlk canlı denemelerde karşılaşılan `MAX_TOKENS` kesilmeleri, 60 sn zaman aşımları ve ücretsiz katman hız sınırları (15 RPM / HTTP 429 ve geçici HTTP 503); `thinkingLevel=LOW`, sabit üç stratejili JSON şeması, senaryo bazlı checkpoint kaydı ve sınırlı retry mekanizmasıyla tamamen aşılmıştır.