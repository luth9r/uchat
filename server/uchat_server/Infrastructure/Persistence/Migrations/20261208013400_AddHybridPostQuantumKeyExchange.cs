using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using uchat_server.Infrastructure.Persistence;

#nullable disable

namespace uchat_server.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261208013400_AddHybridPostQuantumKeyExchange")]
    public partial class AddHybridPostQuantumKeyExchange : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "KeyExchangeInitiatorUserId",
                table: "Chats",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KeyExchangePayload",
                table: "Chats",
                type: "TEXT",
                maxLength: 8192,
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "KeyExchangeInitiatorUserId",
                table: "Chats");

            migrationBuilder.DropColumn(
                name: "KeyExchangePayload",
                table: "Chats");
        }
    }
}
