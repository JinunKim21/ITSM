using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Itsm.Api.Data.Migrations
{
    /// <summary>
    /// 첨부를 파일 업로드에서 링크(SharePoint 등)로 바꿈. 이미 올린 파일은 주소가 없어 링크로 옮길 수 없으므로
    /// 지우지 않고 TicketAttachments_FileBackup 테이블에 옮겨 둔다(행이 있을 때만 생김). 파일 내용은 App_Data/attachments에 그대로 있다.
    /// 백업이 필요 없어지면 테이블과 폴더를 직접 지우면 된다.
    /// </summary>
    public partial class AttachmentLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.SqlDeferred("""
                IF EXISTS (SELECT 1 FROM TicketAttachments)
                BEGIN
                    SELECT * INTO TicketAttachments_FileBackup FROM TicketAttachments;
                    DELETE FROM TicketAttachments;
                END
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_TicketAttachments_Users_UploadedById",
                table: "TicketAttachments");

            migrationBuilder.DropColumn(
                name: "ContentType",
                table: "TicketAttachments");

            migrationBuilder.DropColumn(
                name: "SizeBytes",
                table: "TicketAttachments");

            migrationBuilder.DropColumn(
                name: "StorageKey",
                table: "TicketAttachments");

            migrationBuilder.RenameColumn(
                name: "UploadedById",
                table: "TicketAttachments",
                newName: "AddedById");

            migrationBuilder.RenameColumn(
                name: "UploadedAt",
                table: "TicketAttachments",
                newName: "AddedAt");

            migrationBuilder.RenameColumn(
                name: "FileName",
                table: "TicketAttachments",
                newName: "Name");

            migrationBuilder.RenameIndex(
                name: "IX_TicketAttachments_UploadedById",
                table: "TicketAttachments",
                newName: "IX_TicketAttachments_AddedById");

            migrationBuilder.AddColumn<string>(
                name: "Url",
                table: "TicketAttachments",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketAttachments_Users_AddedById",
                table: "TicketAttachments",
                column: "AddedById",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 링크는 파일 첨부로 되돌릴 수 없어 지운다.
            migrationBuilder.SqlDeferred("DELETE FROM TicketAttachments;");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketAttachments_Users_AddedById",
                table: "TicketAttachments");

            migrationBuilder.DropColumn(
                name: "Url",
                table: "TicketAttachments");

            migrationBuilder.RenameColumn(
                name: "Name",
                table: "TicketAttachments",
                newName: "FileName");

            migrationBuilder.RenameColumn(
                name: "AddedById",
                table: "TicketAttachments",
                newName: "UploadedById");

            migrationBuilder.RenameColumn(
                name: "AddedAt",
                table: "TicketAttachments",
                newName: "UploadedAt");

            migrationBuilder.RenameIndex(
                name: "IX_TicketAttachments_AddedById",
                table: "TicketAttachments",
                newName: "IX_TicketAttachments_UploadedById");

            migrationBuilder.AddColumn<string>(
                name: "ContentType",
                table: "TicketAttachments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "SizeBytes",
                table: "TicketAttachments",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "StorageKey",
                table: "TicketAttachments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketAttachments_Users_UploadedById",
                table: "TicketAttachments",
                column: "UploadedById",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Up에서 옮겨 둔 파일 첨부를 되살린다(그 사이 지워진 티켓 것은 제외).
            migrationBuilder.SqlDeferred("""
                IF OBJECT_ID('TicketAttachments_FileBackup') IS NOT NULL
                BEGIN
                    SET IDENTITY_INSERT TicketAttachments ON;
                    INSERT INTO TicketAttachments (Id, TicketId, FileName, StorageKey, ContentType, SizeBytes, UploadedById, UploadedAt)
                    SELECT b.Id, b.TicketId, b.FileName, b.StorageKey, b.ContentType, b.SizeBytes, b.UploadedById, b.UploadedAt
                    FROM TicketAttachments_FileBackup b
                    WHERE EXISTS (SELECT 1 FROM Tickets t WHERE t.Id = b.TicketId);
                    SET IDENTITY_INSERT TicketAttachments OFF;
                    DROP TABLE TicketAttachments_FileBackup;
                END
                """);
        }
    }
}
