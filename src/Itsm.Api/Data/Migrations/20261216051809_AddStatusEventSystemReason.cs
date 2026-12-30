using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Itsm.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStatusEventSystemReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SystemReason",
                table: "TicketStatusEvents",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SystemReasonValue",
                table: "TicketStatusEvents",
                type: "int",
                nullable: true);

            // 이미 쌓인 시스템 이벤트에 코드 채우기 — 지금까지는 한국어 문장(Reason)만 저장돼 있었다.
            // 문장은 코드가 쓰던 것과 정확히 같은 것만 대상으로 한다(사람이 입력한 사유는 건드리지 않음).
            migrationBuilder.SqlDeferred("""
                UPDATE TicketStatusEvents
                SET SystemReason = N'SlaPauseAutoReleased'
                WHERE SystemReason IS NULL AND Reason = N'상태 전이로 인한 SLA 정지 자동 해제';
                """);

            // "SLA 정책에 따른 자동 종료 (해결 후 7일 경과)" → AutoClosed + 7.
            // 접두어가 공백으로 끝나므로 길이는 LEN(뒤 공백 무시)이 아니라 DATALENGTH/2로 잰다.
            migrationBuilder.SqlDeferred("""
                DECLARE @prefix nvarchar(100) = N'SLA 정책에 따른 자동 종료 (해결 후 ';
                DECLARE @plen int = DATALENGTH(@prefix) / 2;
                UPDATE TicketStatusEvents
                SET SystemReason = N'AutoClosed',
                    SystemReasonValue = TRY_CAST(SUBSTRING(Reason, @plen + 1, CHARINDEX(N'일 경과)', Reason) - @plen - 1) AS int)
                WHERE SystemReason IS NULL
                  AND Reason LIKE N'SLA 정책에 따른 자동 종료 (해결 후 %일 경과)'
                  AND CHARINDEX(N'일 경과)', Reason) > @plen;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SystemReason",
                table: "TicketStatusEvents");

            migrationBuilder.DropColumn(
                name: "SystemReasonValue",
                table: "TicketStatusEvents");
        }
    }
}
