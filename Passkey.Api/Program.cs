using Fido2NetLib;
using Microsoft.AspNetCore.Authentication.JwtBearer;
var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;
var app = builder.Build();

//GET test
app.MapGet("/test", () => "GET test successful!");

// app.MapGet("/", () => "Hello World! hello");

app.Run();
