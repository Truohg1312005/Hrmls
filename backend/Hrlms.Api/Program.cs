using System.Security.Claims;
using System.Text;
using Hrlms.Api.Data;
using Hrlms.Api.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddScoped<TokenService>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ---- Xác thực JWT
var jwt = builder.Configuration.GetSection("Jwt");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!));
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt["Issuer"],
            ValidAudience = jwt["Audience"],
            IssuerSigningKey = signingKey,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
    });
builder.Services.AddAuthorization();

// ---- CORS cho giao diện React (cấu hình trong appsettings: Cors:Origins)
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddPolicy("web", p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// ---- Tạo cơ sở dữ liệu và nạp dữ liệu mẫu
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (app.Configuration.GetValue<bool>("Database:Recreate"))
        await db.Database.EnsureDeletedAsync();
    await db.Database.EnsureCreatedAsync();
    if (app.Configuration.GetValue<bool>("Database:Seed"))
        await Seeder.SeedAsync(db);
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("web");

// Lỗi không lường trước: trả JSON { message } (đã có CORS) để giao diện hiện được nguyên nhân thật
app.UseExceptionHandler(handler => handler.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
    var detail = ex?.InnerException?.Message ?? ex?.Message;
    var msg = app.Environment.IsDevelopment() && detail != null
        ? "Lỗi máy chủ: " + detail : "Lỗi máy chủ, vui lòng thử lại sau";
    await ctx.Response.WriteAsJsonAsync(new { message = msg });
}));
app.UseAuthentication();
app.UseAuthorization();

// Người dùng đang dùng mật khẩu tạm chỉ được gọi /api/auth/* cho đến khi đổi mật khẩu
app.Use(async (ctx, next) =>
{
    var mustChange = ctx.User.Identity?.IsAuthenticated == true && ctx.User.FindFirst("mcp")?.Value == "1";
    if (mustChange && !ctx.Request.Path.StartsWithSegments("/api/auth"))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { message = "Bạn phải đổi mật khẩu trước khi sử dụng chức năng này" });
        return;
    }
    await next();
});

app.MapControllers();
app.Run();
