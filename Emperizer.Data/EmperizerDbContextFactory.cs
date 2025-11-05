using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using System;
using System.IO;

namespace Emperizer.Data
{
    // Used by EF Tools at design-time (PMC: Add-Migration / Update-Database)
    public class EmperizerDbContextFactory : IDesignTimeDbContextFactory<EmperizerDbContext>
    {
        public EmperizerDbContext CreateDbContext(string[] args)
        {
            // 1) Prefer an environment variable if present (handy for CI or moving machines)
            //    Example to set (PowerShell):  $env:EMPERIZER_SQLITE = "Data Source=C:\path\emperizer_dev.db"
            var connectionString = Environment.GetEnvironmentVariable("EMPERIZER_SQLITE");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                // 2) Fallback: match your appsettings.json EXACTLY (absolute path recommended)
                var dbPath = @"C:\Users\rcic2\source\repos\Emperizer\Emperizer.Web\emperizer_dev.db";

                // Ensure the directory exists so EF can create the file if missing
                var dir = Path.GetDirectoryName(dbPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                connectionString = $"Data Source={dbPath}";
            }

            var options = new DbContextOptionsBuilder<EmperizerDbContext>()
                .UseSqlite(connectionString)
                .Options;

            return new EmperizerDbContext(options);
        }
    }
}
