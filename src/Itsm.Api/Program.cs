using System.Globalization;
using System.Text.Json.Serialization;
using Itsm.Api.Data;
using Itsm.Api.Features.Admin;
using Itsm.Api.Features.Assignees;
using Itsm.Api.Features.Attachments;
using Itsm.Api.Features.Board;
using Itsm.Api.Features.Comments;
using Itsm.Api.Features.Export;
using Itsm.Api.Features.Notifications;
using Itsm.Api.Features.SavedViews;
using Itsm.Api.Features.Sla;
using Itsm.Api.Features.StatusWorkflow;
using Itsm.Api.Features.Tickets;
using Itsm.Api.Shared;
using Itsm.Api.Shared.Auth;
using Itsm.Api.Shared.Diagnostics;
using Itsm.Api.Shared.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 요청 밖(백그라운드 작업 등)에서 서버 문구는 기본 언어(한국어)로 — 서버 OS 언어(영문 Windows 등)에 따라 바뀌지 않게.
// 요청 안에서는 아래 UseRequestLocalization이 요청 언어로 덮어쓴다.
CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo(SupportedLocales.Default);

// 파일 로그(FileLog 설정). 콘솔 로그와 Logging:LogLevel 설정은 그대로 함께 쓴다.
builder.AddFileLog();

// 예상하지 못한 예외 → 로그 + 500 { message, errorId }.
builder.Services.AddExceptionHandler<UnexpectedErrorHandler>();

// 상태 확인 주소 /health/live, /health/ready (아래 MapHealthChecks).
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));

// Add services to the container.

builder.Services.AddControllers(options =>
        // 낙관적 동시성 충돌(Ticket.RowVersion) → 409 { code: "VersionConflict" }. 서비스마다 catch하지 않고 여기서 일괄 처리.
        options.Filters.Add<Itsm.Api.Shared.ConcurrencyConflictFilter>())
    // enum을 숫자가 아닌 문자열("InProgress" 등)로 주고받기 위함 — 쿼리스트링 파싱(BoardController)과
    // 요청/응답 바디 직렬화 방식을 일치시킨다.
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
        // 숫자(99 등)는 받지 않는다 — 정의에 없는 값도 그대로 enum이 되어 저장되기 때문.
        new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)))
    // 요청 바디를 읽지 못한 400(모르는 enum 값, 잘못된 JSON, 필수 필드 없음)도 다른 오류와 같은 { message } 형식으로 —
    // 화면은 message를 토스트로 띄운다.
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
    {
        var keys = context.ModelState.Where(e => e.Value?.Errors.Count > 0).Select(e => e.Key).ToList();
        // JSON 오류면 "$.필드"와 함께 액션 파라미터 이름("request")도 들어 있어 "$." 쪽만 보여 준다.
        var jsonFields = keys.Where(k => k.StartsWith("$.")).Select(k => k[2..]).ToList();
        var fields = keys.Any(k => k.StartsWith('$')) ? jsonFields : keys.Where(k => k.Length > 0);
        return new BadRequestObjectResult(new { message = Messages.InvalidRequest(fields) });
    });

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"), DbRetry.Configure));

// 기능별 서비스 (Features/<기능>/ 폴더 단위 — PROJECT_SUMMARY.md 12장 참고)
builder.Services.AddScoped<ISlaCalculator, SlaCalculator>();
builder.Services.AddScoped<ITicketService, TicketService>();
builder.Services.AddScoped<IBoardService, BoardService>();
builder.Services.AddScoped<ITicketExportService, TicketExportService>();
builder.Services.AddScoped<IStatusWorkflowService, StatusWorkflowService>();
builder.Services.AddScoped<IAssigneeService, AssigneeService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<ISavedViewService, SavedViewService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IHolidayService, HolidayService>();
builder.Services.AddScoped<Itsm.Api.Features.Classification.IClassificationService, Itsm.Api.Features.Classification.ClassificationService>();
builder.Services.AddScoped<IAppSettings, AppSettings>();
builder.Services.AddScoped<IAttachmentService, AttachmentService>();

// 알림 메일: 요청은 대기열(EmailQueue)에 넣기만 하고, EmailDispatchService가 백그라운드로 SMTP 발송.
// SMTP 호스트·계정·비밀번호는 appsettings에 두지 않는다 — 개발은 user-secrets, 운영은 환경 변수(Smtp__Host 등).
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.Configure<NotificationOptions>(builder.Configuration.GetSection("Notifications"));
builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailQueue>());
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddHostedService<EmailDispatchService>();
builder.Services.AddScoped<ITicketNotificationService, TicketNotificationService>();

// 사용자 사진(아바타)·사람 검색: Microsoft Graph를 앱 권한(사진 ProfilePhoto.Read.All, 검색 User.Read.All)으로 부른다. 사진은 메모리에 기억.
// AzureAd:TenantId/ClientId/ClientSecret이 없으면 Graph를 부르지 않는다(사진은 이름 첫 글자, 검색은 DB 사용자만) — Features/Users.
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<Itsm.Api.Features.Users.GraphAppClient>();
builder.Services.AddSingleton<Itsm.Api.Features.Users.IUserPhotoSource, Itsm.Api.Features.Users.GraphUserPhotoSource>();
builder.Services.AddSingleton<Itsm.Api.Features.Users.IUserDirectory, Itsm.Api.Features.Users.GraphUserDirectory>();
builder.Services.AddScoped<Itsm.Api.Features.Users.IUserDirectoryService, Itsm.Api.Features.Users.UserDirectoryService>();
builder.Services.AddScoped<Itsm.Api.Features.Users.IUserPhotoService, Itsm.Api.Features.Users.UserPhotoService>();

// Resolved -> Closed 자동 종료 배치 (Phase 3). 실제 배포 시 Hangfire/Quartz.NET 도입 고려 — CLAUDE.md 참고.
builder.Services.AddHostedService<AutoCloseBackgroundService>();

// 현재 로그인 사용자. 컨트롤러는 "누가 했는지"를 요청 바디가 아니라 ICurrentUser(ClaimsPrincipal → User)에서 얻는다.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

// 인증 방식 (위에서부터 먼저 맞는 것 하나):
//   1) DevAuth:Enabled=true  → 개발용 인증(모든 요청을 DevAuth:UserEmail 사용자로). appsettings.Development.json에서만 켠다.
//   2) AzureAd:ClientId 있음 → Entra ID 쿠키 로그인(Shared/Auth/EntraAuthentication). 브라우저는 토큰 없이 HttpOnly 쿠키만.
//   3) 둘 다 없음           → 인증 없음(현재 사용자가 필요한 API는 401).
// TODO(모바일·에이전트): Bearer 토큰 입구가 필요해지면 2)에 AddMicrosoftIdentityWebApi를 추가하고,
//   Authorization 헤더 유무로 스킴을 고르는 정책 스킴을 기본값으로 둔다. ICurrentUser는 클레임만 보므로 그대로 동작한다.
var devAuthEnabled = builder.Configuration.GetValue<bool>("DevAuth:Enabled");
// 개발용 인증은 모든 요청을 한 사용자(보통 관리자)로 로그인시키므로 Development 환경에서만 허용한다.
// 운영에서 환경 변수 실수로 켜지면 조용히 무시하지 않고 기동을 멈춰 바로 드러나게 한다.
if (devAuthEnabled && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException(
        $"DevAuth:Enabled=true는 Development 환경에서만 허용됩니다 (현재 환경: {builder.Environment.EnvironmentName}). 설정을 확인하세요.");
var entraEnabled = !string.IsNullOrWhiteSpace(builder.Configuration["AzureAd:ClientId"]);
if (devAuthEnabled)
{
    builder.Services.AddAuthentication(DevAuthenticationHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, DevAuthenticationHandler>(DevAuthenticationHandler.SchemeName, null);
}
else if (entraEnabled)
{
    builder.Services.AddEntraCookieAuthentication(builder.Configuration);
}
else
{
    builder.Services.AddAuthentication();
}

// 인증 방식이 있으면 모든 엔드포인트(API·SPA 딥링크)를 기본으로 로그인 필수로 한다 — 예외는 [AllowAnonymous](로그인/로그아웃).
// 인증 방식이 없을 때 걸면 Challenge할 스킴이 없어 예외가 나므로 걸지 않는다.
builder.Services.AddAuthorization(options =>
{
    if (devAuthEnabled || entraEnabled)
        options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

// TODO(범위 밖): SignalR(Hubs/) 실시간 업데이트는 Hub 폴더만 준비되어 있고 등록/구현은 비워둔다.
// TODO(범위 밖): Teams/Power BI 실제 연동은 비워둔다.

var app = builder.Build();

// 맨 앞: 뒤의 어느 단계에서 난 예외든 받는다. 응답은 UnexpectedErrorHandler가 만든다.
app.UseExceptionHandler(_ => { });

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Itsm.Api v1"));

    // 개발 환경에서만: 마이그레이션 적용 + 시드 데이터 삽입.
    // 프로덕션에서는 실행하지 않는다 (마이그레이션은 배포 파이프라인에서 별도 적용).
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await SeedData.EnsureSeededAsync(db);
    }
}

// 관리자가 한 명도 없으면 Admin:BootstrapEmails의 사용자를 관리자로 지정한다(모든 환경). 이후 관리자는 관리자 페이지에서 관리.
await AdminBootstrap.RunAtStartupAsync(app.Services);

app.UseHttpsRedirection();

// Phase 5: SPA(React/Vite) 정적 파일 서빙. wwwroot 아래에 index.html + 해시된 JS/CSS 번들이 있다고 가정한다
// (dev 모드에서는 wwwroot가 비어 있어도 무방 — 이 두 미들웨어는 파일이 없으면 그냥 다음 미들웨어로 넘어간다.
// dev 모드에서는 Vite 자체 서버(localhost:5173)를 따로 띄우고 vite.config.ts의 /api 프록시로 이 API와 통신한다).
// UseDefaultFiles가 "/" 요청에 대해 index.html을 기본 문서로 찾도록 하고, 그 뒤의 UseStaticFiles가
// 실제 정적 파일(js/css/이미지 등)을 서빙한다. 순서상 UseDefaultFiles는 반드시 UseStaticFiles보다 먼저 와야
// 한다(내부적으로 기본 문서를 찾아 요청 경로를 다시 쓴 뒤, 그 다음 정적 파일 미들웨어가 실제로 응답한다).
app.UseDefaultFiles();
app.UseStaticFiles();

// 다국어 2단계: 요청 언어 = Accept-Language 헤더(프론트가 모든 API 요청에 ko|en을 붙임). 없거나 모르는 언어면 한국어.
// 서버 문구(Shared/Localization/Messages)가 CurrentUICulture를 보고 언어를 고른다.
// 쿼리스트링·쿠키로 언어를 바꾸는 기본 제공자는 쓰지 않는다(언어는 계정 설정 → 프론트가 헤더로 보냄).
app.UseRequestLocalization(options =>
{
    var cultures = SupportedLocales.All.Select(c => new CultureInfo(c)).ToList();
    options.DefaultRequestCulture = new RequestCulture(SupportedLocales.Default);
    options.SupportedCultures = cultures;
    options.SupportedUICultures = cultures;
    options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// 상태 확인(감시 도구용). 로그인 없이 볼 수 있으므로 본문은 Healthy/Unhealthy 한 단어뿐이고 자세한 원인은 로그에만 남는다.
//   live  = 프로세스가 응답하는지(DB는 보지 않음 — DB가 죽었다고 앱을 재시작할 필요는 없으므로)
//   ready = DB까지 연결되는지(안 되면 503)
app.MapHealthChecks("/health/live", new() { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();

// /api 이하로 들어왔지만 어떤 컨트롤러 액션과도 매칭되지 않는 요청(예: /api/does-not-exist)은
// "존재하지 않는 API 엔드포인트"이지 SPA 클라이언트 사이드 라우트가 아니다. 아래 MapFallbackToFile이 쓰는
// 기본 패턴("{*path:nonfile}")은 경로 prefix를 구분하지 않기 때문에, 이 가드가 없으면 /api/does-not-exist
// 요청도 그대로 index.html(200)을 반환해버린다(SPA 폴백에 API 404가 잡아먹히는 흔한 실수).
// 그래서 "/api/{**path}" 라는 더 구체적인(리터럴 세그먼트 "api"를 포함하는) 패턴의 fallback을 먼저 등록해
// 명시적으로 404를 반환하게 한다 — 같은 fallback 우선순위 안에서는 라우팅이 더 구체적인 템플릿을
// 와일드카드보다 우선 매칭하므로, 아래의 범용 MapFallbackToFile보다 이 라우트가 먼저 선택된다.
app.MapFallback("/api/{**path}", () => Results.NotFound());

// 그 외 나머지 GET 요청(= React Router가 처리할 클라이언트 사이드 라우트, 예: /board/123)은
// index.html로 폴백시켜서 브라우저 새로고침/딥링크로 들어와도 SPA가 라우팅을 이어받을 수 있게 한다.
// AllowAnonymous: index.html에는 데이터가 없어 로그인 없이 내려줘도 된다. 로그인 필수(FallbackPolicy)를 걸어 두면
// 로그아웃 후 돌아오는 /signed-out까지 서버가 곧바로 Microsoft 로그인으로 보내 버린다.
// 다른 화면은 index.html이 뜬 뒤 /api/me 401 → 로그인으로 간다(데이터는 API가 지킨다).
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();
