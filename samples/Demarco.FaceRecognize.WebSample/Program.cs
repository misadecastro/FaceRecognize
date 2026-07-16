using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

// This is the entire integration. Swapping to a real backend means changing the provider line below
// and nothing else — not one line of Pages/Index.cshtml.cs.
builder.Services
    .AddFaceRecognize()
    .AddSimulationProvider();

// A hard backstop. The page enforces a smaller, friendlier limit itself so that an oversized upload
// gets a readable message instead of tripping this and producing a raw 400.
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 10 * 1024 * 1024;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();
app.MapRazorPages();

app.Run();
