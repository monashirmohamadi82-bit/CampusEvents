# Campus Events

Campus Events سامانه‌ای برای مدیریت رویدادهای دانشگاهی است. دانشجویان می‌توانند رویدادهای آینده را ببینند و برای آن‌ها ثبت‌نام کنند. برگزارکنندگان و مدیران نیز رویدادها و ثبت‌نام‌ها را از طریق API مدیریت می‌کنند.

## قابلیت‌های اصلی

- ثبت‌نام و ورود کاربران با نقش‌های دانشجو، برگزارکننده و مدیر
- تأیید ایمیل، بازیابی رمز عبور و مدیریت وضعیت حساب
- ایجاد و مدیریت رویدادها با رعایت مالکیت برگزارکننده
- نمایش عمومی رویدادهای آینده و فعال، همراه با جست‌وجو و فیلتر
- ثبت‌نام دانشجو، فهرست انتظار و ارتقای خودکار نفر بعدی
- مشاهده فهرست ثبت‌نام‌کنندگان برای برگزارکنندهٔ مالک رویداد و مدیر

## فناوری‌ها

- **Backend:** C#، .NET 10 و ASP.NET Core Web API
- **Frontend:** React، TypeScript و Vite
- **Database:** Microsoft SQL Server با Entity Framework Core
- **احراز هویت:** ASP.NET Core Identity و JWT
- **تست Backend:** xUnit و تست‌های یکپارچه با SQL Server

## ساختار مخزن

```text
Backend/
  CampusEvents.Api/             # کنترلرها و نقطهٔ ورود Web API
  CampusEvents.Application/     # سرویس‌ها، قراردادها و DTOها
  CampusEvents.Domain/          # موجودیت‌ها و مفاهیم دامنه
  CampusEvents.Infrastructure/  # EF Core، Identity و Migrationها
  CampusEvents.Tests/           # تست‌های واحد و یکپارچهٔ Backend
Frontend/
  src/                          # کد رابط React و TypeScript
.github/
  workflows/                    # فرایندهای خودکار GitHub Actions
CampusEvents.sln                # Solution دات‌نت
```

## پیش‌نیازها

- .NET 10 SDK
- Node.js 22 یا نسخهٔ سازگار جدیدتر و npm
- SQL Server برای اجرای برنامه
- SQL Server LocalDB روی Windows برای اجرای تست‌های یکپارچه

تست‌ها به `(localdb)\MSSQLLocalDB` متصل می‌شوند و برای تست‌های یکپارچه، پایگاه‌های موقت می‌سازند و Migrationهای لازم را روی همان پایگاه‌های تست اعمال می‌کنند. در نتیجه اجرای کامل تست‌ها روی سیستمی که LocalDB ندارد پشتیبانی نمی‌شود. Workflow مخزن از Windows runner دارای LocalDB استفاده می‌کند.

## پیکربندی محلی

API به Connection String با نام `ConnectionStrings:DefaultConnection` و کلید امضای JWT با نام `Authentication:Jwt:SigningKey` نیاز دارد. مقادیر محلی را با User Secrets تنظیم کنید؛ مقدار واقعی Connection String، رمز یا کلید را در مخزن قرار ندهید.

از ریشهٔ مخزن، دستورها را اجرا کنید. نمونهٔ Connection String زیر برای SQL Server LocalDB در Windows است:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEventsDb;Trusted_Connection=True;TrustServerCertificate=True" --project Backend/CampusEvents.Api
dotnet user-secrets set "Authentication:Jwt:SigningKey" "<کلید تصادفی و محرمانه با حداقل ۳۲ بایت>" --project Backend/CampusEvents.Api
```

مقدار داخل `<...>` فقط راهنماست و باید با یک کلید تصادفی مناسب جایگزین شود؛ آن را عیناً استفاده نکنید. User Secrets برای توسعهٔ محلی است، نه نگهداری Secretهای محیط عملیاتی. در محیط‌های دیگر می‌توان از متغیرهای محیطی مانند `ConnectionStrings__DefaultConnection` و `Authentication__Jwt__SigningKey` استفاده کرد. کلید امضای JWT باید حداقل ۳۲ بایت UTF-8 باشد.

برای ارسال ایمیل‌های تأیید و بازیابی، نشانی فرستنده و App Password جیمیل را نیز به‌صورت Secret تنظیم کنید:

```powershell
dotnet user-secrets set "Email:Gmail:SenderAddress" "<نشانی ایمیل فرستنده>" --project Backend/CampusEvents.Api
dotnet user-secrets set "Email:Gmail:AppPassword" "<App Password>" --project Backend/CampusEvents.Api
```

این مقادیر را در فایل‌های تنظیمات یا Logها قرار ندهید. نشانی Frontend در تنظیمات توسعه روی `http://localhost:5173` است؛ آدرس API در حالت توسعه به‌طور پیش‌فرض `http://localhost:5290` است.

## اجرای پروژه

### پایگاه داده

ابتدا مطمئن شوید Connection String تنظیم شده و SQL Server در دسترس است. از ریشهٔ مخزن، ابزار EF Core را بازیابی و Migrationهای موجود را روی پایگاه دادهٔ انتخاب‌شده اعمال کنید:

```powershell
dotnet tool restore
dotnet ef database update --project Backend/CampusEvents.Infrastructure --startup-project Backend/CampusEvents.Api --context ApplicationDbContext
```

این دستور پایگاه دادهٔ تنظیم‌شده در `DefaultConnection` را تغییر می‌دهد؛ پیش از اجرا، مقصد را بررسی کنید و برای داده‌های مهم نسخهٔ پشتیبان داشته باشید.

### Backend

از ریشهٔ مخزن اجرا کنید:

```powershell
dotnet run --project Backend/CampusEvents.Api
```

در محیط توسعه، مستندات OpenAPI در `/openapi/v1.json` و رابط Swagger در `/swagger` در دسترس هستند.

### Frontend

در پنجرهٔ ترمینال جداگانه:

```powershell
cd Frontend
npm ci
npm run dev
```

Vite نشانی محلی را هنگام اجرا نمایش می‌دهد (معمولاً `http://localhost:5173`). در صورت نیاز به API دیگری، متغیر `VITE_API_BASE_URL` را برای اجرای Frontend تنظیم کنید.

## اجرای تست‌ها و بررسی Frontend

برای اجرای همهٔ تست‌های خودکار فعلی Backend، از ریشهٔ مخزن اجرا کنید:

```powershell
dotnet test CampusEvents.sln --configuration Release
```

این فرمان همهٔ تست‌های xUnit را اجرا می‌کند، از جمله تست‌های یکپارچهٔ SQL Server؛ بنابراین روی Windows باید LocalDB در دسترس باشد. در حال حاضر پروژه تست خودکار Frontend ندارد. بررسی‌های Frontend در CI شامل Build و Lint است و محلی نیز با این فرمان‌ها اجرا می‌شود:

```powershell
cd Frontend
npm ci
npm run build
npm run lint
```

## CI

GitHub Actions با هر Push و Pull Request، Solution را Restore، Build و تست می‌کند. تست‌های Backend روی Windows runner با SQL Server LocalDB اجرا می‌شوند. همچنین CI وابستگی‌های Frontend را نصب کرده، Build و Lint آن را بررسی می‌کند. Workflow در [`.github/workflows/ci.yml`](.github/workflows/ci.yml) قرار دارد.
