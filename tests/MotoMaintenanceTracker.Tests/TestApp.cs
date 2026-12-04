using System.Collections.Concurrent;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotoMaintenanceTracker.Data;

namespace MotoMaintenanceTracker.Tests
{
    internal sealed class TestApp : WebApplicationFactory<Program>
    {
        private readonly string _connectionString = $"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        private readonly SqliteConnection _connection;

        public TestApp()
        {
            _connection = new SqliteConnection(_connectionString);
            _connection.Open();
            using var scope = Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.Configure<KeyManagementOptions>(options =>
                    options.XmlRepository = new TestKeyRepository());
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connectionString));
            });
        }

        public HttpClient NewClient()
        {
            return CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost")
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                _connection.Dispose();
            }
        }

        private sealed class TestKeyRepository : IXmlRepository
        {
            private readonly ConcurrentQueue<XElement> _keys = new();

            public IReadOnlyCollection<XElement> GetAllElements() => _keys.ToArray();

            public void StoreElement(XElement element, string friendlyName) => _keys.Enqueue(new XElement(element));
        }
    }
}
