using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Itsm.Api.Data.Migrations
{
    /// <summary>
    /// 첨부파일 업로드 구현: BlobUrl(쓰이지 않던 자리)을 StorageKey(저장소 안 위치)로 이름을 바꾸고 ContentType을 추가.
    /// EF가 만든 "삭제 후 추가" 대신 이름 변경으로 고쳐 써서 기존 행 값이 남게 했다(기존 행은 사실상 없음).
    /// </summary>
    public partial class AddAttachmentStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "BlobUrl",
                table: "TicketAttachments",
                newName: "StorageKey");

            migrationBuilder.AlterColumn<string>(
                name: "StorageKey",
                table: "TicketAttachments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000);

            migrationBuilder.AddColumn<string>(
                name: "ContentType",
                table: "TicketAttachments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "application/octet-stream");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContentType",
                table: "TicketAttachments");

            migrationBuilder.AlterColumn<string>(
                name: "StorageKey",
                table: "TicketAttachments",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500);

            migrationBuilder.RenameColumn(
                name: "StorageKey",
                table: "TicketAttachments",
                newName: "BlobUrl");
        }
    }
}
