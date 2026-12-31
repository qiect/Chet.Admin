using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chet.Admin.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSecurityHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TokenVersion",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "DataScope",
                table: "Roles",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Self",
                comment: "数据权限范围：All/Dept/DeptAndChild/Self/Custom",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 20,
                oldDefaultValue: "All",
                oldComment: "数据权限范围：All/Dept/DeptAndChild/Self/Custom");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TokenVersion",
                table: "Users");

            migrationBuilder.AlterColumn<string>(
                name: "DataScope",
                table: "Roles",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "All",
                comment: "数据权限范围：All/Dept/DeptAndChild/Self/Custom",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 20,
                oldDefaultValue: "Self",
                oldComment: "数据权限范围：All/Dept/DeptAndChild/Self/Custom");
        }
    }
}
