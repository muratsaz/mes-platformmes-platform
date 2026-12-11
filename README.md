# MesPlatform — Gerçek Zamanlı Üretim ve Makine İzleme Sistemi (MES)

[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![React 19](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)](https://react.dev/)
[![TypeScript](https://img.shields.io/badge/TypeScript-5.x-3178C6?logo=typescript&logoColor=white)](https://www.typescriptlang.org/)
[![SQL Server 2022](https://img.shields.io/badge/SQL%20Server-2022-CC2927?logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/sql-server)
[![SignalR](https://img.shields.io/badge/SignalR-Real--Time-10B981)](https://learn.microsoft.com/aspnet/core/signalr/)
[![xUnit](https://img.shields.io/badge/xUnit-43%2F43%20Passing-16A34A)](https://xunit.net/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)](https://docs.docker.com/compose/)

**MesPlatform**, endüstriyel üretim sahaları için **Clean Architecture**, **.NET 8**, **EF Core 8**, **SignalR**, **SQL Server 2022** ve **React + TypeScript** ile geliştirilmiş, gerçek zamanlı **MES (Manufacturing Execution System)** ve **SCADA** izleme platformudur.

Platform, gerçekçi bir **Kahramanmaraş Tekstil & Ambalaj** sanayi senaryosu üzerine kurgulanmıştır:

| Tesis Kodu | Tesis Adı | Üretim Hatları | Makineler (8 Adet) | Vardiyalar (3 Adet) |
| :--- | :--- | :--- | :--- | :--- |
| `PLT-TEX` | **Kahramanmaraş Tekstil Tesisi** | `LINE-DOK-A` (Dokuma Hattı A)<br>`LINE-IPL-B` (İplik Eğirme Hattı B) | `DOK-01`, `DOK-02`, `DOK-03`<br>`IPL-01`, `IPL-02` | `V1` Gündüz (08:00–16:00)<br>`V2` Akşam (16:00–00:00)<br>`V3` Gece (00:00–08:00) |
| `PLT-PKG` | **Kahramanmaraş Ambalaj Üretim Tesisi** | `LINE-EKS-1` (Film Ekstrüzyon Hattı 1) | `EKS-01`, `EKS-02`, `KES-01` | 7/24 kesintisiz 3 vardiya döngüsü |

---

## Öne Çıkan Özellikler

- **Strict Clean Architecture (.NET 8):** `Domain` katmanının sıfır dış bağımlılığı, `Application` (CQRS/Service & DTO sözleşmeleri), `Infrastructure` (EF Core 8, SQL Server, Serilog, Background Workers) ve `API` (REST + SignalR) arasında sıkı katman ayrımı.
- **Güvenlik & Hat Bazlı Operatör RBAC:** JWT Bearer Access Token + veritabanında **SHA-256** özetli Refresh Token rotasyonu, `Admin`, `ProductionManager` ve `Operator` rolleri; operatörlerin yalnızca atandıkları üretim hattındaki makine ve duruş kayıtları üzerinde işlem yapabilmesi (Line-Scoped Authorization).
- **SignalR ile `< 1 sn` Canlı Telemetri & Alarm Yayını:** `FactoryHub` (`/hubs/factory`) üzerinden makine telemetrisi (hız, sıcaklık, üretim/fire sayaçları, durum), duruş açılış/kapanış ve kritik alarm bildirimlerinin anlık olarak SCADA arayüzüne aktarılması.
- **Saf Domain OEE Motoru (`OeeCalculator`):** Harici bağımlılığı olmayan saf domain servisi ile `Availability × Performance × Quality` hesabı, planlı/plansız duruş ayrımı, zaman penceresi kırpma (*interval clipping*), sıfıra bölme ve `[0, 1]` (`%100`) capping korumaları.
- **Otomatik Duruş Durum Makinesi & `DowntimeEscalationWorker`:** Makine `Down` durumuna geçtiğinde otomatik `DowntimeEvent` başlatma, `Running` olduğunda kapatma ve eşik süresini (`MaxDowntimeAlertMinutes`) aşan uzun duruşlarda arka plan servisi ile otomatik eskalasyon alarmı üretme.
- **Production Hardening & Gözlemlenebilirlik:** ASP.NET Core yerleşik Rate Limiting (`/api/auth/*` brute-force koruması + `429 ProblemDetails`), Serilog yapısal loglama + hassas veri maskeleme, uçtan uca `X-Correlation-Id` izleme, SQL unique index ihlallerinin `409 Conflict` haritalaması ve standart **RFC 7807 `ProblemDetails`** hata yanıtları.
- **Güvenli CSV (Excel) Raporlama:** Vardiya, üretim özeti, duruş ve OEE raporlarının dışa aktarımı sırasında **CSV Formula-Injection (`=`, `+`, `-`, `@`) koruması** ve UTF-8 BOM desteği.
- **Endüstriyel SCADA Arayüzü (React + TypeScript):** Schneider Electric / ABB tasarım çizgisinde yüksek kontrastlı **Yeşil & Beyaz** endüstriyel tasarım, Recharts ile canlı hız/sıcaklık/OEE trend grafikleri ve tek tıkla alarm onay/çözüm akışları.
- **Kapsamlı Otomatik Testler (Unit + Integration):** OEE motoru, duruş durum makinesi, alarm eskalasyonu, JWT rotasyonu, hat bazlı RBAC, CSV dışa aktarım ve Rate Limiting kurallarını doğrulayan **43/43 geçen xUnit** testi (`35 Unit + 8 WebApplicationFactory Integration`).

---

## Sistem Mimarisi

```mermaid
flowchart LR
    SIM["MesPlatform.Simulator<br/>(PLC / IoT Telemetry Worker)"]
    API["MesPlatform.API (.NET 8)<br/>Telemetry / OEE / Downtime / Alert / Cache"]
    WORKER["DowntimeEscalationWorker<br/>(BackgroundService)"]
    DB[("SQL Server 2022<br/>EF Core 8 + Indexed Telemetry")]
    HUB["SignalR Hub (/hubs/factory)<br/>WebSocket Real-Time Stream"]
    WEB["Nginx + React SCADA UI<br/>(MesPlatform.Web)"]

    SIM -->|"HTTP POST /api/telemetry/ingest<br/>(X-Simulator-Api-Key)"| API
    SIM -->|"HTTP GET /api/simulator/commands<br/>(Fault/Overheat/LowSpeed/Recover)"| API
    API -->|"Persist & Query"| DB
    WORKER -->|"Check Active Downtimes"| DB
    WORKER -->|"Publish Escalation Alert"| HUB
    API -->|"Broadcast < 1s"| HUB
    WEB -->|"REST API (JWT Bearer)"| API
    HUB -->|"Live Telemetry, Downtime & Alerts"| WEB
```

---

## Veritabanı İlişki Diyagramı

Aşağıdaki ER diyagramı, platformun 11 çekirdek varlığını ve performans/tutarlılık odaklı kritik indekslerini gösterir:

- **`MachineTelemetry` Composite Index:** `(MachineId, RecordedAtUtc DESC)` bileşik indeksi ile yüksek frekanslı zaman serisi telemetri sorgularında milisaniye düzeyinde okuma performansı.
- **`WorkOrder` Filtered Unique Index (`UX_WorkOrders_MachineId_InProgress`):** Aynı makinede aynı anda yalnızca **1 adet** `InProgress` iş emri bulunmasını veritabanı seviyesinde garanti eder.

```mermaid
erDiagram
    Plant ||--o{ ProductionLine : "has"
    ProductionLine ||--o{ Machine : "contains"
    ProductionLine ||--o{ User : "assigned_operators"
    Role ||--o{ User : "defines"

    Machine ||--o{ MachineTelemetry : "emits (IX_MachineId_RecordedAtUtc)"
    Machine ||--o{ WorkOrder : "executes (UX_WorkOrders_MachineId_InProgress)"
    Machine ||--o{ DowntimeEvent : "experiences"
    Machine ||--o{ Alert : "raises"

    Shift ||--o{ WorkOrder : "schedules"
    Shift ||--o{ DowntimeEvent : "tracks"
    DowntimeReason ||--o{ DowntimeEvent : "categorizes"

    Plant {
        int Id PK
        string Code UK
        string Name
        string Location
        bool IsActive
    }
    ProductionLine {
        int Id PK
        int PlantId FK
        string Code UK
        string Name
        string SectorType
    }
    Machine {
        int Id PK
        int ProductionLineId FK
        string Code UK
        string Name
        decimal IdealCycleTimeSeconds
        decimal MaxTemperatureThreshold
        decimal MinSpeedThreshold
        int MaxDowntimeAlertMinutes
        enum Status
    }
    Shift {
        int Id PK
        string Code UK
        string Name
        time StartTime
        time EndTime
        bool CrossesMidnight
    }
    WorkOrder {
        int Id PK
        string OrderNumber UK
        int MachineId FK
        int ShiftId FK
        int TargetQuantity
        int ProducedQuantity
        int ScrapQuantity
        enum Status
    }
    MachineTelemetry {
        bigint Id PK
        int MachineId FK
        datetime RecordedAtUtc
        decimal Speed
        decimal Temperature
        int ProducedCountDelta
        int ScrapCountDelta
        enum MachineStatus
    }
    DowntimeReason {
        int Id PK
        string Code UK
        string Name
        enum Category
    }
    DowntimeEvent {
        bigint Id PK
        int MachineId FK
        int DowntimeReasonId FK
        int ShiftId FK
        datetime StartedAtUtc
        datetime EndedAtUtc
        bool IsPlanned
        string Notes
    }
    Alert {
        bigint Id PK
        int MachineId FK
        enum AlertType
        enum Severity
        string Message
        enum Status
        datetime CreatedAtUtc
    }
    Role {
        int Id PK
        string Name UK
    }
    User {
        int Id PK
        string Username UK
        string PasswordHash
        int RoleId FK
        int AssignedProductionLineId FK
        string RefreshTokenHash
    }
```

---

## OEE Hesaplama Formülleri ve Uç Durum Korumaları

`MesPlatform.Domain` içindeki saf `OeeCalculator` motoru, uluslararası **OEE (Overall Equipment Effectiveness)** standardına göre aşağıdaki formülleri uygular:

$$\text{Planned Production Time} = \text{Total Window Seconds} - \text{Planned Downtime Seconds}$$

$$\text{Run Time} = \text{Planned Production Time} - \text{Unplanned Downtime Seconds}$$

$$\text{Availability} = \frac{\text{Run Time}}{\text{Planned Production Time}}$$

$$\text{Performance} = \frac{\text{Ideal Cycle Time} \times \text{Total Count}}{\text{Run Time}}$$

$$\text{Quality} = \frac{\text{Good Count}}{\text{Total Count}} \quad \text{veya} \quad \frac{\text{Total Count} - \text{Scrap Count}}{\text{Total Count}}$$

$$\text{OEE} = \text{Availability} \times \text{Performance} \times \text{Quality}$$

### Uç Durum (Edge-Case) Korumaları
1. **Planlı vs. Plansız Duruş Ayrımı:** Bakım/setup gibi *Planlı Duruşlar* (`IsPlanned = true`) toplam pencere süresinden düşülerek `PlannedProductionTime` elde edilir; yalnızca *Plansız Duruşlar* (`IsPlanned = false`) `Availability` metriğini düşürür.
2. **Zaman Penceresi Kırpma (*Interval Clipping*):** Sorgulanan zaman aralığından önce başlayıp içeride biten veya içeride başlayıp hâlâ devam eden (`EndedAtUtc == null`) duruş olayları `[WindowStart, WindowEnd]` sınırlarına kırpılarak yalnızca ilgili pencereye düşen saniyeler hesaba katılır.
3. **Sıfıra Bölme Koruması:** `PlannedProductionTime <= 0`, `RunTime <= 0` veya `TotalCount <= 0` durumlarında `DivideByZeroException` fırlatılmaz; ilgili bileşen güvenli biçimde `0` olarak döndürülür.
4. **`[0, 1]` (`%0` – `%100`) Capping Koruması:** Sensör gürültüsü veya ideal çevrim süresinden hızlı anlık üretim durumlarında `Availability`, `Performance`, `Quality` ve `OEE` değerleri `[0, 1]` (`%0` – `%100`) aralığına sabitlenir.

---

## Tek Komutla Kurulum (`docker-compose up --build`)

Tüm yığını (SQL Server 2022 + .NET 8 API + PLC Simulator + Nginx/React SCADA UI) tek komutla ayağa kaldırabilirsiniz:

### 1. Ortam Değişkenlerini Hazırlayın
```bash
# Linux / macOS
cp .env.example .env

# Windows PowerShell
Copy-Item .env.example .env
```

### 2. Tüm Servisleri Derleyin ve Başlatın
```bash
docker compose up --build
```

API başlangıçta veritabanı migrasyonlarını otomatik uygular ve Kahramanmaraş Tekstil & Ambalaj demo verilerini (`MesDbSeeder`) yükler.

### 3. Erişim Adresleri
| Servis | Adres | Açıklama |
| :--- | :--- | :--- |
| **SCADA Web Dashboard** | `http://localhost:3000` | React + TypeScript endüstriyel izleme arayüzü |
| **Swagger / OpenAPI** | `http://localhost:5000/swagger` | İnteraktif REST API dokümantasyonu |
| **Health Check** | `http://localhost:5000/health` | API ve SQL Server sağlık kontrolü |
| **SignalR Hub** | `http://localhost:5000/hubs/mes` | Gerçek zamanlı WebSocket telemetri/alarm akışı |

---

## Yerel Geliştirme Kurulumu

Docker olmadan yerel ortamda geliştirmek için **.NET 8 SDK**, **Node.js 22+** ve çalışan bir **SQL Server** örneği gereklidir.

```powershell
# 1. Yalnızca SQL Server konteynerini başlatın (opsiyonel)
docker compose up -d sqlserver

# 2. Çözümü derleyin ve 35/35 birim testini çalıştırın
dotnet restore MesPlatform.sln
dotnet build MesPlatform.sln
dotnet test MesPlatform.sln --verbosity normal

# 3. API'yi başlatın (Terminal 1)
dotnet run --project src/MesPlatform.API

# 4. PLC Telemetri Simülatörünü başlatın (Terminal 2)
dotnet run --project src/MesPlatform.Simulator

# 5. React SCADA arayüzünü Vite ile başlatın (Terminal 3)
cd src/MesPlatform.Web
npm ci
npm run dev
# -> http://localhost:5173
```

---

## Demo Kullanıcıları & RBAC Matrisi

Veritabanı ilk açılışta aşağıdaki 3 demo kullanıcı hesabı ile otomatik olarak tohumlanır (*seeded*):

| Kullanıcı Adı | Şifre | Rol | Erişim & Yetki Kapsamı |
| :--- | :--- | :--- | :--- |
| `admin` | `Admin123!` | `Admin` | Tam sistem yönetimi, kullanıcı/rol yönetimi, makine/hat CRUD, simülatör arıza tetikleme, tüm tesisler ve raporlar |
| `manager` | `Manager123!` | `ProductionManager` | Tüm hatlarda iş emri yönetimi, OEE & duruş analizi, alarm çözümleme, CSV rapor dışa aktarımı, simülatör tetikleme |
| `operator` | `Operator123!` | `Operator` | **Hat Bazlı Kısıtlı Erişim (`LINE-DOK-A`):** Yalnızca atandığı dokuma hattındaki makineleri izleme, duruş nedeni sınıflandırma ve hat alarmlarını onaylama |

---

## Demo Arıza Tetikleme Rehberi

Sistemin gerçek zamanlı anomali algılama, otomatik duruş kaydı ve SignalR alarm akışını canlı test etmek için iki yöntem kullanabilirsiniz:

### Yöntem 1: Web Arayüzü (`/admin`)
1. `admin / Admin123!` veya `manager / Manager123!` ile giriş yapın.
2. Sol menüden **Yönetim & Simülatör (`/admin`)** ekranına geçin.
3. Hedef makineyi (ör. `DOK-01` veya `EKS-01`) ve senaryoyu seçip **Tetikle** butonuna basın:
   - **`Fault`:** Makineyi ani arıza (`Down`) durumuna geçirir, otomatik `DowntimeEvent` açar ve kritik alarm üretir.
   - **`Overheat`:** Makine sıcaklığını `MaxTemperatureThreshold` üstüne çıkararak yüksek sıcaklık alarmı tetikler.
   - **`LowSpeed`:** Makine hızını `MinSpeedThreshold` altına düşürerek düşük hız / performans uyarısı üretir.
   - **`Recover`:** Aktif arıza senaryosunu temizler, makineyi tekrar `Running` durumuna alır ve açık duruşu kapatır.

### Yöntem 2: REST API (`POST /api/simulator/trigger`)
```bash
curl -X POST "http://localhost:5000/api/simulator/trigger" \
  -H "Authorization: Bearer <ACCESS_TOKEN>" \
  -H "Content-Type: application/json" \
  -d '{
    "machineId": 1,
    "scenario": "Overheat",
    "durationSeconds": 60
  }'
```
> Geçerli `scenario` değerleri: `"Fault"`, `"Overheat"`, `"LowSpeed"`, `"Recover"`.

---

## Teknoloji Yığını & Klasör Yapısı

### Teknoloji Yığını
| Katman | Teknolojiler |
| :--- | :--- |
| **Backend** | .NET 8, ASP.NET Core Web API, Entity Framework Core 8, SignalR, FluentValidation, Serilog, Swashbuckle (Swagger) |
| **Veritabanı** | Microsoft SQL Server 2022 (Composite & Filtered Unique Indexes) |
| **Frontend** | React 19, TypeScript, Vite, Tailwind CSS, TanStack Query, Recharts, SignalR JS Client, Lucide Icons |
| **Test & Kalite** | xUnit, FluentAssertions, GitHub Actions CI |
| **Altyapı** | Docker, Docker Compose, Nginx Reverse Proxy |

### Klasör Yapısı
```text
.
├── .github/
│   └── workflows/
│       └── ci.yml                       # GitHub Actions (Backend, Frontend, Docker CI)
├── src/
│   ├── MesPlatform.Domain/              # Saf Entity, Enum, Domain Exception & OeeCalculator (0 bağımlılık)
│   ├── MesPlatform.Application/         # Servis arayüzleri, DTO'lar, Validator'lar, iş kuralları
│   ├── MesPlatform.Infrastructure/      # EF Core MesDbContext, Migration, Seed, Auth, Workers, CSV Export
│   ├── MesPlatform.API/                 # REST Controller'lar, SignalR MesHub, Middleware & Dockerfile
│   ├── MesPlatform.Simulator/           # Gerçekçi PLC/IoT telemetri ve arıza simülatörü Worker
│   └── MesPlatform.Web/                 # React + TypeScript SCADA Dashboard & Nginx Dockerfile
├── tests/
│   └── MesPlatform.UnitTests/           # 35/35 xUnit birim testleri (OEE, Downtime, CSV, Domain)
├── docker-compose.yml                   # Tek komutla tüm yığın orkestrasyonu
├── .env.example                         # Örnek ortam değişkenleri
├── MesPlatform.sln                      # .NET 8 çözüm dosyası
└── README.md
```
