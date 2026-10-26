using AptitudeTest.UI;
using AptitudeTest.UI.Services;
using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Connect to our backend API (running on port 5108)
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri("http://localhost:5108/") });

builder.Services.AddBlazoredLocalStorage();
builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthStateProvider>();
builder.Services.AddScoped<AuthenticationService>();
builder.Services.AddScoped<UserProfileStateService>();

await builder.Build().RunAsync();
