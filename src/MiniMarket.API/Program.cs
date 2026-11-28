using MiniMarket.API;

await using var app = await MiniMarketHost.CreateAsync(new WebApplicationOptions { Args = args });
await app.RunAsync();
