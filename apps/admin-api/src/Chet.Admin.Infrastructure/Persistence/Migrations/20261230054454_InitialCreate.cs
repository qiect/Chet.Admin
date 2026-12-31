using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chet.Admin.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false, comment: "操作用户ID"),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, comment: "操作用户名"),
                    Action = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false, comment: "操作类型"),
                    Module = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false, comment: "操作模块"),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false, comment: "操作描述"),
                    TargetId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true, comment: "操作目标ID"),
                    HttpMethod = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false, comment: "HTTP方法"),
                    RequestPath = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false, comment: "请求路径"),
                    RequestData = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true, comment: "请求数据"),
                    StatusCode = table.Column<int>(type: "INTEGER", nullable: false),
                    ClientIp = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false, comment: "客户端IP"),
                    UserAgent = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true, comment: "用户代理"),
                    Duration = table.Column<long>(type: "INTEGER", nullable: false),
                    OperatedAt = table.Column<DateTime>(type: "TEXT", nullable: false, comment: "操作时间")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                },
                comment: "操作日志表");

            migrationBuilder.CreateTable(
                name: "Departments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, comment: "部门名称"),
                    Code = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false, comment: "部门编码"),
                    Leader = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true, comment: "负责人"),
                    Phone = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true, comment: "联系电话"),
                    Email = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true, comment: "邮箱"),
                    ParentId = table.Column<int>(type: "INTEGER", nullable: false, comment: "父部门ID"),
                    Sort = table.Column<int>(type: "INTEGER", nullable: false, comment: "排序号"),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false, comment: "是否启用"),
                    DepartmentEntityId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Departments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Departments_Departments_DepartmentEntityId",
                        column: x => x.DepartmentEntityId,
                        principalTable: "Departments",
                        principalColumn: "Id");
                },
                comment: "部门表");

            migrationBuilder.CreateTable(
                name: "Dictionaries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DictType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false, comment: "字典类型编码"),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, comment: "字典名称"),
                    Value = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, comment: "字典值"),
                    Label = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, comment: "字典标签"),
                    Sort = table.Column<int>(type: "INTEGER", nullable: false, comment: "排序号"),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false, comment: "是否启用"),
                    Remark = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true, comment: "备注"),
                    ParentId = table.Column<int>(type: "INTEGER", nullable: false, comment: "父级ID"),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dictionaries", x => x.Id);
                },
                comment: "字典表");

            migrationBuilder.CreateTable(
                name: "Files",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FileName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false, comment: "原始文件名"),
                    StoredName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false, comment: "存储文件名"),
                    FilePath = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false, comment: "文件路径"),
                    ContentType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, comment: "内容类型"),
                    FileSize = table.Column<long>(type: "INTEGER", nullable: false, comment: "文件大小(字节)"),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true, comment: "描述"),
                    UploaderId = table.Column<int>(type: "INTEGER", nullable: true, comment: "上传者ID"),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false, comment: "创建时间")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Files", x => x.Id);
                },
                comment: "文件管理表");

            migrationBuilder.CreateTable(
                name: "Menus",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, comment: "菜单名称"),
                    Path = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false, comment: "菜单路径"),
                    Component = table.Column<string>(type: "TEXT", maxLength: 255, nullable: true, comment: "组件路径"),
                    Redirect = table.Column<string>(type: "TEXT", maxLength: 255, nullable: true, comment: "重定向路径"),
                    Icon = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true, comment: "图标"),
                    ParentId = table.Column<int>(type: "INTEGER", nullable: false, comment: "父菜单ID"),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, comment: "菜单类型"),
                    Sort = table.Column<int>(type: "INTEGER", nullable: false, comment: "排序号"),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false, comment: "是否启用"),
                    IsExternal = table.Column<bool>(type: "INTEGER", nullable: false, comment: "是否外链"),
                    IsCache = table.Column<bool>(type: "INTEGER", nullable: false, comment: "是否缓存"),
                    IsVisible = table.Column<bool>(type: "INTEGER", nullable: false, comment: "是否显示"),
                    Permission = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true, comment: "权限标识"),
                    Description = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true, comment: "权限/按钮描述"),
                    MenuEntityId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Menus", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Menus_Menus_MenuEntityId",
                        column: x => x.MenuEntityId,
                        principalTable: "Menus",
                        principalColumn: "Id");
                },
                comment: "菜单表");

            migrationBuilder.CreateTable(
                name: "NotificationRecipients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    NotificationId = table.Column<int>(type: "INTEGER", nullable: false, comment: "通知ID"),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false, comment: "用户ID"),
                    IsRead = table.Column<bool>(type: "INTEGER", nullable: false, comment: "是否已读"),
                    ReadAt = table.Column<DateTime>(type: "TEXT", nullable: true, comment: "已读时间")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationRecipients", x => x.Id);
                },
                comment: "通知接收者表");

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false, comment: "标题"),
                    Content = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false, comment: "内容"),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, comment: "类型"),
                    Priority = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, comment: "优先级"),
                    SenderId = table.Column<int>(type: "INTEGER", nullable: true, comment: "发送者ID"),
                    IsGlobal = table.Column<bool>(type: "INTEGER", nullable: false, comment: "是否全局通知"),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false, comment: "创建时间")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                },
                comment: "通知公告表");

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false, comment: "角色编码"),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, comment: "角色名称"),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true, comment: "角色描述"),
                    Sort = table.Column<int>(type: "INTEGER", nullable: false, comment: "排序号"),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false, comment: "是否启用"),
                    DataScope = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, defaultValue: "All", comment: "数据权限范围：All/Dept/DeptAndChild/Self/Custom"),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                },
                comment: "角色表");

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, comment: "用户名"),
                    Email = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false, comment: "用户邮箱，用于登录和通知"),
                    PasswordHash = table.Column<string>(type: "TEXT", nullable: false, comment: "密码哈希值，使用 BCrypt 算法生成"),
                    RefreshToken = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true, comment: "刷新令牌，用于获取新的访问令牌"),
                    RefreshTokenExpiryTime = table.Column<DateTime>(type: "TEXT", nullable: true, comment: "刷新令牌过期时间"),
                    Avatar = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true, comment: "用户头像URL"),
                    DepartmentId = table.Column<int>(type: "INTEGER", nullable: true, comment: "部门ID"),
                    LoginFailCount = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0, comment: "连续登录失败次数"),
                    LockedUntil = table.Column<DateTime>(type: "TEXT", nullable: true, comment: "锁定截止时间"),
                    PasswordChangedAt = table.Column<DateTime>(type: "TEXT", nullable: true, comment: "密码最后修改时间"),
                    MustChangePassword = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false, comment: "是否需要强制修改密码"),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false, comment: "创建时间"),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false, comment: "更新时间")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                },
                comment: "用户信息表");

            migrationBuilder.CreateTable(
                name: "RoleDataScopeDepts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RoleId = table.Column<int>(type: "INTEGER", nullable: false, comment: "角色ID"),
                    DepartmentId = table.Column<int>(type: "INTEGER", nullable: false, comment: "部门ID")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleDataScopeDepts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoleDataScopeDepts_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RoleDataScopeDepts_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "角色自定义数据权限部门关联表");

            migrationBuilder.CreateTable(
                name: "RoleMenus",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "INTEGER", nullable: false),
                    MenuId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleMenus", x => new { x.RoleId, x.MenuId });
                    table.ForeignKey(
                        name: "FK_RoleMenus_Menus_MenuId",
                        column: x => x.MenuId,
                        principalTable: "Menus",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RoleMenus_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "角色菜单关联表");

            migrationBuilder.CreateTable(
                name: "UserRoles",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "INTEGER", nullable: false),
                    RoleId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_UserRoles_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserRoles_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "用户角色关联表");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_OperatedAt",
                table: "AuditLogs",
                column: "OperatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId",
                table: "AuditLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_Code",
                table: "Departments",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Departments_DepartmentEntityId",
                table: "Departments",
                column: "DepartmentEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_Dictionaries_DictType",
                table: "Dictionaries",
                column: "DictType");

            migrationBuilder.CreateIndex(
                name: "IX_Files_CreatedAt",
                table: "Files",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Menus_MenuEntityId",
                table: "Menus",
                column: "MenuEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_Menus_ParentId",
                table: "Menus",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationRecipients_NotificationId_UserId",
                table: "NotificationRecipients",
                columns: new[] { "NotificationId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationRecipients_UserId",
                table: "NotificationRecipients",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_CreatedAt",
                table: "Notifications",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_RoleDataScopeDepts_DepartmentId",
                table: "RoleDataScopeDepts",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleDataScopeDepts_Role_Dept",
                table: "RoleDataScopeDepts",
                columns: new[] { "RoleId", "DepartmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleMenus_MenuId",
                table: "RoleMenus",
                column: "MenuId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Code",
                table: "Roles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_RoleId",
                table: "UserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_DepartmentId",
                table: "Users",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "Dictionaries");

            migrationBuilder.DropTable(
                name: "Files");

            migrationBuilder.DropTable(
                name: "NotificationRecipients");

            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "RoleDataScopeDepts");

            migrationBuilder.DropTable(
                name: "RoleMenus");

            migrationBuilder.DropTable(
                name: "UserRoles");

            migrationBuilder.DropTable(
                name: "Departments");

            migrationBuilder.DropTable(
                name: "Menus");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
