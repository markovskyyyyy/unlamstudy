using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnlamStudy.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSubjectVotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SubjectVotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    ElectiveKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Difficulty = table.Column<int>(type: "integer", nullable: false),
                    RecommendedModality = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectVotes", x => x.Id);
                    table.CheckConstraint("CK_SubjectVotes_Difficulty_Range", "\"Difficulty\" >= 1 AND \"Difficulty\" <= 6");
                    table.CheckConstraint("CK_SubjectVotes_SingleTarget", "(\"SubjectId\" IS NOT NULL AND \"ElectiveKey\" IS NULL) OR (\"SubjectId\" IS NULL AND \"ElectiveKey\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_SubjectVotes_Subjects_SubjectId",
                        column: x => x.SubjectId,
                        principalTable: "Subjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SubjectVotes_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SubjectVotes_ElectiveKey",
                table: "SubjectVotes",
                column: "ElectiveKey");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectVotes_SubjectId",
                table: "SubjectVotes",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectVotes_UserId_ElectiveKey",
                table: "SubjectVotes",
                columns: new[] { "UserId", "ElectiveKey" },
                unique: true,
                filter: "\"ElectiveKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectVotes_UserId_SubjectId",
                table: "SubjectVotes",
                columns: new[] { "UserId", "SubjectId" },
                unique: true,
                filter: "\"SubjectId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubjectVotes");
        }
    }
}
