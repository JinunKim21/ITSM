using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Itsm.Api.Data.Migrations
{
    /// <summary>
    /// 우선순위(Ticket.Priority, SlaPolicy.Priority)와 최초 응답 시간(SlaPolicy.FirstResponseHours)을 없앤다 — 사용자 결정(2026-12-21).
    /// SLA는 카테고리당 1행: 카테고리마다 "보통"(Normal) 행만 남기고 "긴급" 행은 지운다(보통 값을 이어받음).
    /// Down은 우선순위를 전부 보통으로 되돌리고, 카테고리마다 긴급 행을 기본값(2h/24h, 3일)으로 다시 만든다.
    /// </summary>
    public partial class RemovePriority : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tickets_Priority",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_SlaPolicies_CategoryId_Priority",
                table: "SlaPolicies");

            // 카테고리당 1행만 남긴다(아래 유니크 인덱스). 보통 행이 없는 카테고리는 없지만(카테고리 추가 시 2행 생성),
            // 혹시 있으면 긴급 행을 남긴다 — 카테고리마다 정책이 하나는 있어야 SLA·자동 종료가 동작한다.
            migrationBuilder.SqlDeferred("""
                DELETE p FROM SlaPolicies p
                WHERE p.Priority <> 'Normal'
                  AND EXISTS (SELECT 1 FROM SlaPolicies n WHERE n.CategoryId = p.CategoryId AND n.Priority = 'Normal');
                """);

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "FirstResponseHours",
                table: "SlaPolicies");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "SlaPolicies");

            migrationBuilder.CreateIndex(
                name: "IX_SlaPolicies_CategoryId",
                table: "SlaPolicies",
                column: "CategoryId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SlaPolicies_CategoryId",
                table: "SlaPolicies");

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "Tickets",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Normal");

            migrationBuilder.AddColumn<int>(
                name: "FirstResponseHours",
                table: "SlaPolicies",
                type: "int",
                nullable: false,
                defaultValue: 8);

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "SlaPolicies",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Normal");

            migrationBuilder.SqlDeferred("""
                INSERT INTO SlaPolicies (CategoryId, Priority, FirstResponseHours, ResolutionHours, AutoCloseDaysAfterResolved)
                SELECT CategoryId, 'Urgent', 2, 24, 3 FROM SlaPolicies WHERE Priority = 'Normal';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_Priority",
                table: "Tickets",
                column: "Priority");

            migrationBuilder.CreateIndex(
                name: "IX_SlaPolicies_CategoryId_Priority",
                table: "SlaPolicies",
                columns: new[] { "CategoryId", "Priority" },
                unique: true);
        }
    }
}
