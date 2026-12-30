using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Itsm.Api.Data.Migrations
{
    /// <summary>
    /// 티켓 유형(Type: Hardware/Account/Software/Network)을 관리자가 관리하는 시스템 + 카테고리로 바꾼다(2026-12-21).
    /// - 기본 시스템 9개·카테고리 7개를 넣는다(운영 DB에도 필요해서 시드가 아니라 여기서).
    /// - 기존 티켓: 시스템 = "기타", 카테고리 = Account → "System Admin Req", 그 외 → "Bug/Error".
    /// - SLA 정책: 유형 × 우선순위 → 카테고리 × 우선순위. 카테고리마다 우선순위별로 기존 정책값(그 우선순위의 첫 행)을
    ///   이어받고, 없으면 기본값(보통 8h/72h, 긴급 2h/24h, 3일).
    /// </summary>
    public partial class AddTicketSystemCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---- 1) 시스템·카테고리 테이블 + 기본 목록 ----
            migrationBuilder.CreateTable(
                name: "TicketSystems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketSystems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TicketCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketCategories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TicketSystems_Name",
                table: "TicketSystems",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketCategories_Name",
                table: "TicketCategories",
                column: "Name",
                unique: true);

            migrationBuilder.SqlDeferred("""
                INSERT INTO TicketSystems (Name, SortOrder, IsActive) VALUES
                    (N'VTS/VKS', 1, 1),
                    (N'전결/웹전표/비관시', 2, 1),
                    (N'MANSA', 3, 1),
                    (N'VCSM/VCRM/VSRM', 4, 1),
                    (N'RCSM/RYSC/WCSM', 5, 1),
                    (N'PLM', 6, 1),
                    (N'MES', 7, 1),
                    (N'SAP', 8, 1),
                    (N'기타', 9, 1);

                INSERT INTO TicketCategories (Name, SortOrder, IsActive) VALUES
                    (N'Data/Query', 1, 1),
                    (N'Bug/Error', 2, 1),
                    (N'Additional Function Dev', 3, 1),
                    (N'Update', 4, 1),
                    (N'Upgrade', 5, 1),
                    (N'System Admin Req', 6, 1),
                    (N'Interface Error', 7, 1);
                """);

            // ---- 2) 티켓: Type → SystemId + CategoryId ----
            migrationBuilder.AddColumn<int>(
                name: "SystemId",
                table: "Tickets",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "Tickets",
                type: "int",
                nullable: true);

            migrationBuilder.SqlDeferred("""
                UPDATE Tickets SET
                    SystemId = (SELECT Id FROM TicketSystems WHERE Name = N'기타'),
                    CategoryId = CASE WHEN Type = 'Account'
                        THEN (SELECT Id FROM TicketCategories WHERE Name = N'System Admin Req')
                        ELSE (SELECT Id FROM TicketCategories WHERE Name = N'Bug/Error') END;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Tickets_Type",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Tickets");

            migrationBuilder.AlterColumn<int>(
                name: "SystemId",
                table: "Tickets",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CategoryId",
                table: "Tickets",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_SystemId",
                table: "Tickets",
                column: "SystemId");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_CategoryId",
                table: "Tickets",
                column: "CategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_TicketSystems_SystemId",
                table: "Tickets",
                column: "SystemId",
                principalTable: "TicketSystems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_TicketCategories_CategoryId",
                table: "Tickets",
                column: "CategoryId",
                principalTable: "TicketCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // ---- 3) SLA 정책: 유형 × 우선순위 → 카테고리 × 우선순위 ----
            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "SlaPolicies",
                type: "int",
                nullable: true);

            // 옛 유니크 인덱스(Type, Priority)는 임시 Type 값이 겹치므로 먼저 지운다.
            migrationBuilder.DropIndex(
                name: "IX_SlaPolicies_Type_Priority",
                table: "SlaPolicies");

            // 새 행은 Type 자리에 임시 값을 넣고(아직 NOT NULL), 옛 행(CategoryId 없음)을 지운 뒤 Type 열을 없앤다.
            migrationBuilder.SqlDeferred("""
                INSERT INTO SlaPolicies (Type, CategoryId, Priority, FirstResponseHours, ResolutionHours, AutoCloseDaysAfterResolved)
                SELECT N'-', c.Id, d.Priority,
                       COALESCE(o.FirstResponseHours, d.FirstResponseHours),
                       COALESCE(o.ResolutionHours, d.ResolutionHours),
                       COALESCE(o.AutoCloseDaysAfterResolved, d.AutoCloseDaysAfterResolved)
                FROM TicketCategories c
                CROSS JOIN (VALUES (N'Normal', 8, 72, 3), (N'Urgent', 2, 24, 3))
                    AS d(Priority, FirstResponseHours, ResolutionHours, AutoCloseDaysAfterResolved)
                OUTER APPLY (
                    SELECT TOP 1 p.FirstResponseHours, p.ResolutionHours, p.AutoCloseDaysAfterResolved
                    FROM SlaPolicies p
                    WHERE p.CategoryId IS NULL AND p.Priority = d.Priority
                    ORDER BY p.Id) AS o;

                DELETE FROM SlaPolicies WHERE CategoryId IS NULL;
                """);

            migrationBuilder.DropColumn(
                name: "Type",
                table: "SlaPolicies");

            migrationBuilder.AlterColumn<int>(
                name: "CategoryId",
                table: "SlaPolicies",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SlaPolicies_CategoryId_Priority",
                table: "SlaPolicies",
                columns: new[] { "CategoryId", "Priority" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SlaPolicies_TicketCategories_CategoryId",
                table: "SlaPolicies",
                column: "CategoryId",
                principalTable: "TicketCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        /// <remarks>
        /// 되돌리기: 티켓 유형은 카테고리 "System Admin Req" → Account, 그 외 → Software로 근사한다(시스템 정보는 사라짐).
        /// SLA 정책은 유형 4 × 우선순위 2로 다시 만들고, 값은 우선순위별 첫 카테고리 정책값을 쓴다.
        /// </remarks>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SlaPolicies_TicketCategories_CategoryId",
                table: "SlaPolicies");

            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_TicketCategories_CategoryId",
                table: "Tickets");

            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_TicketSystems_SystemId",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_CategoryId",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_SystemId",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_SlaPolicies_CategoryId_Priority",
                table: "SlaPolicies");

            // ---- 티켓 ----
            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "Tickets",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Software");

            migrationBuilder.SqlDeferred("""
                UPDATE t SET Type = CASE WHEN c.Name = N'System Admin Req' THEN N'Account' ELSE N'Software' END
                FROM Tickets t JOIN TicketCategories c ON c.Id = t.CategoryId;
                """);

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "SystemId",
                table: "Tickets");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_Type",
                table: "Tickets",
                column: "Type");

            // ---- SLA 정책 ----
            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "SlaPolicies",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CategoryId",
                table: "SlaPolicies",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.SqlDeferred("""
                INSERT INTO SlaPolicies (Type, CategoryId, Priority, FirstResponseHours, ResolutionHours, AutoCloseDaysAfterResolved)
                SELECT t.Type, NULL, d.Priority,
                       COALESCE(o.FirstResponseHours, d.FirstResponseHours),
                       COALESCE(o.ResolutionHours, d.ResolutionHours),
                       COALESCE(o.AutoCloseDaysAfterResolved, d.AutoCloseDaysAfterResolved)
                FROM (VALUES (N'Hardware'), (N'Account'), (N'Software'), (N'Network')) AS t(Type)
                CROSS JOIN (VALUES (N'Normal', 8, 72, 3), (N'Urgent', 2, 24, 3))
                    AS d(Priority, FirstResponseHours, ResolutionHours, AutoCloseDaysAfterResolved)
                OUTER APPLY (
                    SELECT TOP 1 p.FirstResponseHours, p.ResolutionHours, p.AutoCloseDaysAfterResolved
                    FROM SlaPolicies p JOIN TicketCategories c ON c.Id = p.CategoryId
                    WHERE p.Priority = d.Priority
                    ORDER BY c.SortOrder, c.Id) AS o;

                DELETE FROM SlaPolicies WHERE Type IS NULL;
                """);

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "SlaPolicies");

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                table: "SlaPolicies",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SlaPolicies_Type_Priority",
                table: "SlaPolicies",
                columns: new[] { "Type", "Priority" },
                unique: true);

            migrationBuilder.DropTable(
                name: "TicketCategories");

            migrationBuilder.DropTable(
                name: "TicketSystems");
        }
    }
}
