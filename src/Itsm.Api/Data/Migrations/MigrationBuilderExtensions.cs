using Microsoft.EntityFrameworkCore.Migrations;

namespace Itsm.Api.Data.Migrations
{
    internal static class MigrationBuilderExtensions
    {
        /// <summary>
        /// 마이그레이션에서 직접 쓰는 SQL은 Sql() 대신 이걸로 실행한다(EXEC로 감싸 실행 순간에 컴파일).
        /// SQL Server는 배치를 통째로 먼저 컴파일하는데, `dotnet ef migrations script`는 마이그레이션 하나를
        /// 한 배치로 묶는다. 그래서 같은 마이그레이션에서 추가한 열을 바로 쓰거나, --idempotent 스크립트를
        /// 그 열이 이미 삭제된 DB에 다시 실행하면 "Invalid column name"으로 실패한다.
        /// </summary>
        public static void SqlDeferred(this MigrationBuilder migrationBuilder, string sql) =>
            migrationBuilder.Sql($"EXEC(N'{sql.Replace("'", "''")}');");
    }
}
