# Yapay Zekâ Destekli Log Analizi ve NVIDIA NIM Entegrasyonu

## 1. Kapsam
- `BusinessLayer/Abstract/ILogAnalysisService.cs` & `BusinessLayer/Concrete/LogAnalysisService.cs`: Serilog'un `logs/*.txt` günlük dosyalarını `FileShare.ReadWrite` ile salt-okunur okur, hata (`[ERR]`, `[FTL]`) ve uyarı (`[WRN]`) sayılarını çıkarır, gönderim öncesinde olası `Bearer` token ve parola/anahtar atamalarını maskeler (`[REDACTED]`), ardından yapılandırılmış AI sağlayıcısından Türkçe özet, hata kalıpları ve aksiyon önerileri üretir.
- `BusinessLayer/CQRS/Queries/GetLogFilesQuery.cs`, `BusinessLayer/CQRS/Commands/AnalyzeLogFileCommand.cs`, `BusinessLayer/CQRS/Handlers/LogAnalysisHandlers.cs` ve `BusinessLayer/ValidationRules/AnalyzeLogFileValidator.cs`: MediatR + FluentValidation pipeline entegrasyonu ve path traversal engellemesi.
- `WebUI/Controllers/AdminLogAnalysisController.cs` & `WebUI/Views/AdminLogAnalysis/Index.cshtml`: Yalnızca `System Admin` (`AccessPolicies.Admin`) rolüne açık, `ai-generation` rate-limit politikası ve CSRF korumalı yönetim ekranı.
- `BusinessLayer/Concrete/AiBlogService.cs`: `Ai:Endpoint` ayarı üzerinden OpenAI `/v1/responses` yanında OpenAI-uyumlu `/v1/chat/completions` ve NVIDIA NIM (`enable_thinking: false`, kırpma ve HTML tırnak onarımı) desteği.

## 2. Yapılandırma (`Ai` Bölümü)
Hem **AI Blog Üretici** hem **AI Log Analizi** aynı yapılandırmayı kullanır. Anahtarlar kaynak kodda tutulmaz; yerelde `dotnet user-secrets`, canlıda hosting ortam değişkenleri üzerinden tanımlanır:

- `Ai:ApiKey`: Sağlayıcı API anahtarı (`nvapi-...` veya `sk-...`, `Bearer` öneki olmadan)
- `Ai:Model`: Örn. `nvidia/nemotron-3.5-lightning-30b-a3b`
- `Ai:Endpoint`: Örn. `https://integrate.api.nvidia.com/v1/chat/completions` (boş bırakılırsa `https://api.openai.com/v1/responses` kullanılır)

## 3. Doğrulama Sonuçları
- `scripts/Test-QualityGate.ps1 -MinimumCoverage 70` (Release derlemesi):
  - **xUnit Testleri:** 529 geçti, 0 başarısız, 0 atlanan
  - **BusinessLayer Satır Kapsamı:** %88,13 (1937 / 2198 satır)
- Yerel tarayıcı doğrulaması (`http://localhost:5157`): `AdminLogAnalysis` ve `AdminBlog/Create?ai=1` ekranları gerçek NVIDIA NIM anahtarı ile uçtan uca doğrulandı.
