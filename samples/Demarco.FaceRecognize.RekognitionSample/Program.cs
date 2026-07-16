using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

// The whole integration. Set Rekognition:Region (appsettings or AWS_REGION-style environment override) and
// make sure AWS credentials are resolvable — the SDK looks in environment variables, the shared profile, and
// the instance role. The library has no credentials setting, deliberately.
//
// Unlike the AuraFace harness there is no fallback to the simulation here: this app exists to exercise
// Rekognition, and silently answering with a stub would defeat the point.
// Registered only when a region is configured. AddFaceRecognize() on its own registers an IFaceComparer whose
// factory demands a provider — by design, so a missing provider is caught at resolution rather than becoming a
// mysterious failure result later. That design is right, and it means this harness cannot leniently probe for
// a comparer: asking for one would trigger the factory and throw. So we do not register the library at all
// until there is something for it to talk to.
var region = builder.Configuration["Rekognition:Region"];

if (!string.IsNullOrWhiteSpace(region))
{
    builder.Services
        .AddFaceRecognize()
        .AddRekognitionProvider(options => options.Region = region);
}

builder.Services.Configure<FormOptions>(options =>
{
    // Rekognition itself caps inline image bytes at 5 MB; the provider rejects oversized images locally
    // before spending a billed call. This is just the transport backstop.
    options.MultipartBodyLengthLimit = 12 * 1024 * 1024;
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
