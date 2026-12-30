using System.Runtime.CompilerServices;

namespace Itsm.Api.Tests.Infrastructure;

internal static class DisableFileLog
{
    /// <summary>테스트로 띄운 API가 소스 폴더에 로그 파일을 만들지 않게. 로그 자체를 보는 테스트만 UseSetting으로 켠다.</summary>
    [ModuleInitializer]
    internal static void Init() => Environment.SetEnvironmentVariable("FileLog__Enabled", "false");
}
