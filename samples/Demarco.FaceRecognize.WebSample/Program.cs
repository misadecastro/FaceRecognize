using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

// This is the entire integration, and the provider line is the only thing that changes between a stub and
// real recognition. Pages/Index.cshtml.cs has never been touched.
//
// Set AuraFace:ModelDirectory (appsettings or environment) to the directory holding scrfd_10g_bnkps.onnx and
// glintr100.onnx, from https://huggingface.co/fal/AuraFace-v1. Without it, the harness falls back to the
// simulation so it still starts on a machine that has not downloaded 265 MB.
var modelDirectory = builder.Configuration["AuraFace:ModelDirectory"];

builder.Services.AddFaceRecognize();

if (!string.IsNullOrWhiteSpace(modelDirectory))
{
    builder.Services.AddAuraFaceProvider(options => options.ModelDirectory = modelDirectory);
}
else
{
    builder.Services.AddSimulationProvider();
}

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
