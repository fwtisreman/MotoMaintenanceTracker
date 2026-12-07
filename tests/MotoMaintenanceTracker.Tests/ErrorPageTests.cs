using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static MotoMaintenanceTracker.Tests.AccountAndOwnershipTests;

namespace MotoMaintenanceTracker.Tests
{
    public class ErrorPageTests
    {
        [Fact]
        public async Task MissingConnectionReturnsCustom500WithoutConfigurationDetails()
        {
            using var app = new WebApplicationFactory<Program>();
            using var production = app.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = ""
                    }));
            });
            using var client = production.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

            var home = await client.GetAsync("/");
            Assert.Equal(HttpStatusCode.OK, home.StatusCode);

            var response = await client.GetAsync("/Account/Login");
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore == true);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("Something went wrong", body);
            Assert.DoesNotContain("ConnectionStrings:DefaultConnection", body);
        }

        [Fact]
        public async Task MissingRouteAndOwnedResourceReturnCustom404()
        {
            using var app = new TestApp();
            using var client = app.NewClient();

            var unknown = await client.GetAsync("/missing/workshop/page");
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
            Assert.Contains("Page not found", await unknown.Content.ReadAsStringAsync());

            await Register(client, "rider@example.com");
            var missing = await client.GetAsync("/Motorcycles/Details/42");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Contains("Open my garage", await missing.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task RejectedFormPostReturnsCustom400()
        {
            using var app = new TestApp();
            using var client = app.NewClient();

            // A form post without an antiforgery token is rejected as a bad request.
            var response = await client.PostAsync("/Account/Login",
                new FormUrlEncodedContent(new Dictionary<string, string>()));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("Bad request", body);
            Assert.Contains("Back to home", body);
        }

        [Theory]
        [InlineData("GET")]
        [InlineData("POST")]
        public async Task ProductionExceptionReturnsCustom500WithoutDetails(string method)
        {
            using var app = new TestApp();
            using var production = app.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.ConfigureServices(services =>
                    services.Configure<MvcOptions>(options => options.Filters.Add(new ThrowOnHomeFilter())));
            });
            using var client = production.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
            using var request = new HttpRequestMessage(new HttpMethod(method), "/");
            if (method == "POST")
            {
                var token = await GetToken(client, "/Account/Login");
                request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["__RequestVerificationToken"] = token
                });
            }

            var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore == true);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("Something went wrong", body);
            Assert.Contains("Back to home", body);
            Assert.DoesNotContain("private test exception", body);
            Assert.DoesNotContain(nameof(ThrowOnHomeFilter), body);
        }

        private sealed class ThrowOnHomeFilter : IActionFilter
        {
            public void OnActionExecuting(ActionExecutingContext context)
            {
                if (context.RouteData.Values["controller"]?.ToString() == "Home" &&
                    context.RouteData.Values["action"]?.ToString() == "Index")
                    throw new InvalidOperationException("private test exception");
            }

            public void OnActionExecuted(ActionExecutedContext context)
            {
            }
        }
    }
}
