using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using ClickEntrega.Data;
using ClickEntrega.Services;
using System.Text;
using System.Text.Json.Serialization;

namespace ClickEntrega
{
    public class Program
    {
        public static void Main(string[] args)
        {
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

            var builder = WebApplication.CreateBuilder(args);
            var connectionString = builder.Configuration.GetConnectionString("ClickEntregaContext")
                ?? throw new InvalidOperationException("Connection string 'ClickEntregaContext' not found.");

            var dbProvider = builder.Configuration.GetValue<string>("DatabaseProvider") ?? "Npgsql";
            var jwtKey = Environment.GetEnvironmentVariable("JWT_SIGNING_KEY")
                ?? builder.Configuration["Jwt:Key"]
                ?? throw new InvalidOperationException("JWT signing key not configured.");
            var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "ClickEntrega";
            var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "ClickEntregaClients";

            builder.Services.AddDbContext<ClickEntregaContext>(options =>
            {
                if (string.Equals(dbProvider, "Sqlite", StringComparison.OrdinalIgnoreCase))
                {
                    options.UseSqlite(connectionString);
                }
                else
                {
                    options.UseNpgsql(connectionString);
                }
            });

            builder.Services.AddScoped<IPasswordHasherService, PasswordHasherService>();
            builder.Services.AddScoped<ITokenService>(_ =>
                new TokenService(jwtKey, jwtIssuer, jwtAudience));

            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = jwtIssuer,
                        ValidAudience = jwtAudience,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
                    };
                });
            builder.Services.AddAuthorization();
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("DefaultCors", policy =>
                {
                    policy.AllowAnyHeader()
                        .AllowAnyMethod()
                        .WithOrigins("https://localhost:5001", "http://localhost:5000");
                });
            });

            var useFakeBus = builder.Configuration.GetValue<bool>("UseFakeMessageBus") || builder.Environment.IsDevelopment();
            if (useFakeBus)
            {
                builder.Services.AddSingleton<IMessageBusService, FakeMessageBusService>();
            }
            else
            {
                builder.Services.AddSingleton<IMessageBusService, MessageBusService>();
                builder.Services.AddHostedService<NotificationConsumerService>();
            }
            builder.Services.AddHostedService<OrderTimeoutService>();

            builder.Services.AddControllers()
                .AddJsonOptions(x => x.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);
            
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddHealthChecks()
                .AddDbContextCheck<ClickEntregaContext>("database");
            builder.Services.AddSwaggerGen(c =>
            {
                c.CustomSchemaIds(type => (type.FullName ?? type.Name).Replace("+", "."));
            });

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ClickEntregaContext>();
                db.Database.Migrate();
                // Seed empresa SP COMIDA
                var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();
                ClickEntrega.Services.DbSeeder.SeedAsync(db, passwordHasher).GetAwaiter().GetResult();
            }

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            if (!app.Environment.IsDevelopment())
            {
                app.UseHsts();
            }
            app.UseExceptionHandler(errorApp =>
            {
                errorApp.Run(async context =>
                {
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    context.Response.ContentType = "application/problem+json";

                    var feature = context.Features.Get<IExceptionHandlerPathFeature>();
                    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
                    if (feature?.Error != null)
                    {
                        logger.LogError(feature.Error, "Unhandled exception for request {Path}", context.Request.Path);
                    }

                    await context.Response.WriteAsJsonAsync(new
                    {
                        title = "Erro interno do servidor",
                        status = 500,
                        detail = "Ocorreu um erro inesperado. Tente novamente mais tarde."
                    });
                });
            });
            app.UseHttpsRedirection();
            app.UseDefaultFiles();
            app.UseStaticFiles();

            app.UseRouting();
            app.UseCors("DefaultCors");
            app.Use(async (context, next) =>
            {
                context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                context.Response.Headers["X-Frame-Options"] = "DENY";
                context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                await next();
            });

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();
            app.MapHealthChecks("/health");

            app.MapFallbackToFile("index.html");

            app.Run();
        }
    }
}
