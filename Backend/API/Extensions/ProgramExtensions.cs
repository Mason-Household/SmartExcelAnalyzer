using Microsoft.EntityFrameworkCore;
using System.Text;
using Qdrant.Client;
using API.Properties;
using API.Middleware;
using API.Attributes;
using Persistence.Hubs;
using Application.Queries;
using Application.Services;
using Persistence.Database;
using Persistence.Repositories;
using Microsoft.OpenApi.Models;
using FluentValidation.AspNetCore;
using System.Diagnostics.CodeAnalysis;
using Domain.Persistence.Configuration;
using Grpc.Net.Client;
using Qdrant.Client.Grpc;
using System.Net;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace API.Extensions;

public static class ProgramExtensions
{
    [ExcludeFromCodeCoverage]
    public static WebApplication ConfigureSmartExcelAnalyzerProgram(string[] args) => WebApplication.CreateBuilder(args)
        .AddSmartExcelFileAnalyzerVariables()
        .ConfigureLogging()
        .ConfigureMediatR()
        .ConfigureSwagger()
        .ConfigureDatabase()
        .ConfigureDocumentStore()
        .ConfigureServices()
        .ConfigureApiAccess()
        .ConfigureAuthentication()
        .ConfigureHttpClient()
        .ConfigureLLMService()
        .Build()
        .ConfigureMiddleware();
    
    public static WebApplicationBuilder AddSmartExcelFileAnalyzerVariables(this WebApplicationBuilder? builder)
    {
        builder ??= WebApplication.CreateBuilder();
        builder!.Configuration.AddJsonFile(ConfigurationConstants.AppSettingsJson, optional: true, reloadOnChange: true);
        builder.Configuration.AddJsonFile(
            string.Format(ConfigurationConstants.AppSettingsEnvironmentJson, builder.Environment.EnvironmentName), 
            optional: true, 
            reloadOnChange: true
        );
        builder.Configuration.AddEnvironmentVariables();
        return builder;
    }

    public static WebApplicationBuilder ConfigureLogging(this WebApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole();
        builder.Logging.AddDebug();
        builder.Logging.SetMinimumLevel(LogLevel.Information);
        
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Information);
        
        builder.Services.AddLogging();
        builder.Services.AddApplicationInsightsTelemetry();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        builder.Logging.AddConfiguration(builder.Configuration.GetSection(ConfigurationConstants.LoggingSection));
        return builder;
    }

    public static WebApplicationBuilder ConfigureHttpClient(this WebApplicationBuilder builder)
    {
        builder.Services.AddHttpClient(ConfigurationConstants.DefaultClientName, 
            client =>
            {
                client.Timeout = TimeSpan.FromMinutes(30);
                client.DefaultRequestVersion = HttpVersion.Version11;
                client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;
            }
        );
        return builder;
    }

    public static WebApplicationBuilder ConfigureApiAccess(this WebApplicationBuilder builder)
    {
        var isDevelopment = builder.Environment.IsDevelopment();
        var allowedOrigins = GetAllowedOrigins(builder.Configuration);
        builder.Services.AddSignalR(options => {
            options.EnableDetailedErrors = isDevelopment;
        });
        builder.Services.AddHealthChecks();
        builder.Services.AddControllers(options => options.AddCommonResponseTypes());
        builder.Services.AddCors(options =>
        {
            options.AddPolicy(ConfigurationConstants.CorsPolicyName, policy =>
            {
                policy
                    .WithOrigins(allowedOrigins)
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowCredentials();
            });
        });

        return builder;
    }

    /// <summary>
    /// Origins allowed to call the API from a browser, read from Cors:AllowedOrigins.
    /// Falls back to the local development origins when nothing is configured.
    /// </summary>
    public static string[] GetAllowedOrigins(IConfiguration configuration)
    {
        var configured = configuration
            .GetSection(ConfigurationConstants.CorsAllowedOriginsSection)
            .Get<string[]>();
        return configured is { Length: > 0 } ? configured : ConfigurationConstants.DefaultAllowedOrigins;
    }

    /// <summary>
    /// Every endpoint requires a valid sign-in token unless it opts out with AllowAnonymous.
    /// Tokens are verified against the configured OpenID Connect issuer (Cognito or the local mock).
    /// </summary>
    public static WebApplicationBuilder ConfigureAuthentication(this WebApplicationBuilder builder)
    {
        var authOptions = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        if (string.IsNullOrWhiteSpace(authOptions.Authority) || string.IsNullOrWhiteSpace(authOptions.ClientId))
            throw new InvalidOperationException(ConfigurationConstants.ValidationMessages.AuthValidation);

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => ConfigureJwtBearer(options, authOptions));
        builder.Services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });
        builder.Services.AddSingleton<IUserIdProvider, SubjectUserIdProvider>();
        return builder;
    }

    public static void ConfigureJwtBearer(JwtBearerOptions options, AuthOptions authOptions)
    {
        options.Authority = authOptions.Authority;
        if (!string.IsNullOrWhiteSpace(authOptions.MetadataAddress))
            options.MetadataAddress = authOptions.MetadataAddress;
        var metadataUrl = options.MetadataAddress ?? options.Authority;
        options.RequireHttpsMetadata = metadataUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = authOptions.Authority.TrimEnd('/'),
            // Cognito access tokens carry no "aud"; the client is checked in OnTokenValidated instead.
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            NameClaimType = UserIdentity.SubjectClaim,
        };
        options.Events = new JwtBearerEvents
        {
            // Browsers can't set headers on WebSocket requests, so SignalR sends the token in the query string.
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments(ConfigurationConstants.ProgressHubEndpoint))
                    context.Token = accessToken;
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                if (!IsTokenForClient(context.Principal, authOptions.ClientId))
                    context.Fail("Token was not issued to this app's client.");
                else if (UserIdentity.GetUserId(context.Principal) is null)
                    context.Fail("Token has no subject.");
                return Task.CompletedTask;
            },
        };
    }

    public static bool IsTokenForClient(System.Security.Claims.ClaimsPrincipal? principal, string clientId)
    {
        if (principal is null) return false;
        if (principal.FindFirst("token_use")?.Value is { } tokenUse && tokenUse != "access") return false;
        // A token that names its client (client_id in Cognito access tokens, azp elsewhere) must name
        // this app; "aud" is only consulted when neither is present, so a matching audience can't
        // override a different client.
        var clientClaims = principal.FindAll(c => c.Type is "client_id" or "azp").ToList();
        if (clientClaims.Count > 0) return clientClaims.All(c => c.Value == clientId);
        return principal.FindAll("aud").Any(c => c.Value == clientId);
    }

    public static WebApplicationBuilder ConfigureDatabase(this WebApplicationBuilder builder)
    {
        var databaseOptions = builder.Configuration.GetSection(ConfigurationConstants.DatabaseOptionsSection);
        builder.Services.Configure<DatabaseOptions>(databaseOptions);
        builder.Services
            .AddOptions<DatabaseOptions>()
            .Validate(options => options.PORT > 0, ConfigurationConstants.ValidationMessages.QdrantPortValidation)
            .Validate(options => options.SAVE_BATCH_SIZE > 0, ConfigurationConstants.ValidationMessages.QdrantBatchSizeValidation)
            .Validate(options => !string.IsNullOrEmpty(options.HOST), ConfigurationConstants.ValidationMessages.QdrantHostValidation)
            .Validate(options => options.MAX_CONNECTION_COUNT > 0, ConfigurationConstants.ValidationMessages.QdrantMaxConnectionValidation)
            // .Validate(options => !string.IsNullOrEmpty(options.QDRANT_API_KEY), ConfigurationConstants.ValidationMessages.QdrantApiKeyValidation)
            .Validate(options => !string.IsNullOrEmpty(options.DatabaseName), ConfigurationConstants.ValidationMessages.QdrantDatabaseNameValidation)
            .Validate(options => !string.IsNullOrEmpty(options.CollectionName), ConfigurationConstants.ValidationMessages.QdrantCollectionNameValidation)
            .Validate(options => !string.IsNullOrEmpty(options.CollectionNameTwo), ConfigurationConstants.ValidationMessages.QdrantCollectionNameTwoValidation);
        builder.Services.AddSingleton(sp => 
        {
            var options = databaseOptions.Get<DatabaseOptions>();
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
            
            // Configure HTTP/2 for unencrypted connections
            AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

            // Get the API key, ensuring it's not null or empty
            var apiKey = options!.QDRANT_API_KEY ?? Environment.GetEnvironmentVariable("QDRANT_API_KEY");
            if (string.IsNullOrEmpty(apiKey))
            {
                throw new InvalidOperationException("Qdrant API key is not configured. Please set DatabaseOptions__QDRANT_API_KEY or QDRANT_API_KEY environment variable.");
            }

            var grpcPort = options.GRPC_PORT > 0 ? options.GRPC_PORT : 6334;
            var logger = sp.GetRequiredService<ILogger<Program>>();
            logger.LogInformation(
                "Initializing QdrantClient against {Host}:{GrpcPort} (gRPC), API Key: {ApiKeyPrefix}...",
                options.HOST, grpcPort, apiKey[..Math.Min(5, apiKey.Length)]);

            return new QdrantClient(
                host: options.HOST,
                port: grpcPort,
                https: options.USE_HTTPS,
                apiKey: apiKey
            );
        });
        builder.Services.AddSingleton<IQdrantClient, QdrantClientWrapper>();
        builder.Services.AddScoped<IDatabaseWrapper, QdrantDatabaseWrapper>();
        builder.Services.AddScoped<IVectorDbRepository, VectorRepository>();
        return builder;
    }
    
    public static WebApplicationBuilder ConfigureLLMService(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ILLMServiceLoadBalancer, LLMLoadBalancer>();
        builder.Services.Configure<LLMServiceOptions>(builder.Configuration.GetSection(ConfigurationConstants.LLMServiceOptionsSection));
        builder.Services
            .AddOptions<LLMServiceOptions>()
            .Validate(options => options.LLM_SERVICE_URLS.Count > 0, ConfigurationConstants.ValidationMessages.LLMServiceUrlsValidation)
            .Validate(options => !string.IsNullOrEmpty(options.LLM_SERVICE_URL), ConfigurationConstants.ValidationMessages.LLMServiceUrlValidation);
        builder.Services.AddScoped<ILLMRepository, LLMRepository>();
        return builder;
    }

    public static WebApplicationBuilder ConfigureMediatR(this WebApplicationBuilder builder)
    {
        builder.Services
            .AddFluentValidationAutoValidation()
            .AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(SubmitQuery).Assembly));
        return builder;
    }

    public static WebApplicationBuilder ConfigureServices(this WebApplicationBuilder builder)
    {
        builder.Services.AddMemoryCache();
        builder.Services.AddScoped<IExcelFileService, ExcelFileService>();
        builder.Services.AddScoped<ProgressHub>();
        builder.Services.AddScoped<IProgressHubWrapper, ProgressHubWrapper>();
        builder.Services.AddScoped(typeof(IWebRepository<>), typeof(WebRepository<>));
        return builder;
    }

    public static WebApplicationBuilder ConfigureSwagger(this WebApplicationBuilder builder)
    {
        builder.Services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc(
                ConfigurationConstants.SwaggerConfig.Version, 
                new OpenApiInfo 
                { 
                    Title = ConfigurationConstants.SwaggerConfig.Title, 
                    Version = ConfigurationConstants.SwaggerConfig.Version,
                    Description = ConfigurationConstants.SwaggerConfig.Description,
                });
            c.OperationFilter<SwaggerFileOperationFilter>();
            var bearerScheme = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Paste the signed-in user's access token.",
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
            };
            c.AddSecurityDefinition("Bearer", bearerScheme);
            c.AddSecurityRequirement(new OpenApiSecurityRequirement { [bearerScheme] = Array.Empty<string>() });
        });
        return builder;
    }

    /// <summary>
    /// Postgres holds who owns which document. Requires ConnectionStrings:Documents.
    /// </summary>
    public static WebApplicationBuilder ConfigureDocumentStore(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString(ConfigurationConstants.DocumentsConnectionName);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(ConfigurationConstants.ValidationMessages.DocumentsConnectionValidation);
        builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<IDocumentStore, DocumentStore>();
        return builder;
    }

    /// <summary>
    /// Applies pending EF Core migrations, retrying while Postgres starts up.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public static async Task<WebApplication> MigrateDocumentStore(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var scope = app.Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
                logger.LogInformation("Document store schema is up to date");
                return app;
            }
            catch (Exception ex) when (attempt < 20)
            {
                logger.LogWarning("Postgres not ready (attempt {Attempt}): {Message}", attempt, ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
        }
    }

    public static async Task<WebApplication> ConfigureCollections(this WebApplication app)
    {
        using (var scope = app.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var logger = services.GetRequiredService<ILogger<Program>>();
            var qdrantClient = services.GetRequiredService<QdrantClient>();
            
            try
            {
                // Try to create the collections if they don't exist
                var options = services.GetRequiredService<IOptions<DatabaseOptions>>();
                var vectorSize = 384;
                
                // Create documents collection
                try
                {
                    await qdrantClient.CreateCollectionAsync(
                        options.Value.CollectionName,
                        new VectorParams { Size = (uint)vectorSize, Distance = Distance.Cosine }
                    );
                    logger.LogInformation("Created collection: {CollectionName}", options.Value.CollectionName);
                }
                catch (Exception ex) when (ex.Message.Contains("already exists"))
                {
                    logger.LogInformation("Collection {CollectionName} already exists", options.Value.CollectionName);
                }
                
                // Create summaries collection
                try
                {
                    await qdrantClient.CreateCollectionAsync(
                        options.Value.CollectionNameTwo,
                        new VectorParams { Size = 1, Distance = Distance.Cosine }
                    );
                    logger.LogInformation("Created collection: {CollectionName}", options.Value.CollectionNameTwo);
                }
                catch (Exception ex) when (ex.Message.Contains("already exists"))
                {
                    logger.LogInformation("Collection {CollectionName} already exists", options.Value.CollectionNameTwo);
                }

                // Every read filters on user_id and document_id. user_id is a tenant
                // index, Qdrant's recommended layout for many users in one collection.
                foreach (var collection in new[] { options.Value.CollectionName, options.Value.CollectionNameTwo })
                {
                    await qdrantClient.CreatePayloadIndexAsync(
                        collection,
                        QdrantDatabaseWrapper.UserIdField,
                        PayloadSchemaType.Keyword,
                        new PayloadIndexParams { KeywordIndexParams = new KeywordIndexParams { IsTenant = true } }
                    );
                    await qdrantClient.CreatePayloadIndexAsync(
                        collection,
                        QdrantDatabaseWrapper.DocumentIdField,
                        PayloadSchemaType.Keyword
                    );
                }
                logger.LogInformation("Payload indexes on user_id and document_id are in place");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred while initializing collections");
            }
        }
        return app;
    }

    public static WebApplication ConfigureMiddleware(this WebApplication app)
    {
        var isDevelopment = app.Environment.IsDevelopment();
        if (isDevelopment)
        {
            app.UseSwagger()
            .UseSwaggerUI(options => 
            {
                options.RoutePrefix = "swagger";
            });
            app.UseDeveloperExceptionPage();
        }
        app.UseCors(ConfigurationConstants.CorsPolicyName);

        // Then routing
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<ExceptionMiddleware>();
        // Configure WebSockets with proper options
        var webSocketOptions = new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) };
        foreach (var origin in GetAllowedOrigins(app.Configuration))
            webSocketOptions.AllowedOrigins.Add(origin);
        app.UseWebSockets(webSocketOptions);
        
        // Request headers will carry sign-in tokens, so only log them in development.
        app.Use(async (context, next) =>
        {
            if (isDevelopment && context.Request.Path.StartsWithSegments("/progressHub"))
            {
                var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
                logger.LogInformation("SignalR request received: {Path} {Method} {QueryString}",
                    context.Request.Path,
                    context.Request.Method,
                    context.Request.QueryString);
                    
                foreach (var header in context.Request.Headers)
                {
                    logger.LogInformation("Header: {Key}={Value}", header.Key, header.Value);
                }
            }
            
            await next();
        });
        
        // Other middleware...
        // app.UseHttpsRedirection();
        app.UseStaticFiles();
        app.UseDefaultFiles();
        //app.UseAuthorization();
        
        // Map controllers and health checks
        app.MapControllers();
        app.MapHealthChecks(ConfigurationConstants.HealthCheckEndpoint).AllowAnonymous();
        
        // Map hub endpoint - make sure this comes after all other middleware
        app.MapHub<ProgressHub>("/progressHub");
        
        return app;
    }

    public static class ConfigurationConstants
    {
        public const string LoggingSection = "Logging";
        public const string CorsPolicyName = "CorsPolicy";
        public const string CorsAllowedOriginsSection = "Cors:AllowedOrigins";
        public static readonly string[] DefaultAllowedOrigins = [
            "http://localhost",
            "http://localhost:81",
            "http://localhost:3000",
            "http://localhost:5173"
        ];
        public const string HealthCheckEndpoint = "/health";
        public const string DefaultClientName = "DefaultClient";
        public const string DocumentsConnectionName = "Documents";
        public const string AppSettingsJson = "appsettings.json";
        public const string ProgressHubEndpoint = "/progressHub";
        public const string FrontendUrl = "http://localhost:3000";
        public const string DatabaseOptionsSection = "DatabaseOptions";
        public const string LLMServiceOptionsSection = "LLMServiceOptions";
        public const string AppSettingsEnvironmentJson = "appsettings.{0}.json";
        public static readonly string[] SupportedUrls = [
            "http://localhost:5000", 
            "https://localhost:44359", 
            "http://localhost:5000",
            "http://localhost:3000" 
        ];
        public static class ValidationMessages
        {
            public const string DocumentsConnectionValidation = "The document store is not configured. Set ConnectionStrings__Documents to a Postgres connection string (see README).";
            public const string QdrantPortValidation = "Qdrant Port must be set.";
            public const string AuthValidation = "Sign-in is not configured. Set Auth__Authority and Auth__ClientId (see README: Sign-in).";
            public const string QdrantApiKeyValidation = "Qdrant API Key must be set.";
            public const string LLMServiceUrlValidation = "LLM_SERVICE_URL must be set.";
            public const string QdrantHostValidation = "Qdrant Host String must be set.";
            public const string LLMServiceUrlsValidation = "LLM_SERVICE_URLS must be set.";
            public const string QdrantBatchSizeValidation = "Qdrant Save Batch Size must be set.";
            public const string QdrantDatabaseNameValidation = "Qdrant Database Name must be set.";
            public const string QdrantCollectionNameValidation = "Qdrant Collection Name must be set.";
            public const string QdrantMaxConnectionValidation = "Qdrant Max Connection Count must be set.";
            public const string QdrantCollectionNameTwoValidation = "Qdrant Collection Name Two must be set.";
        }

        public static class SwaggerConfig
        {
            public const string Version = "v1";
            public const string LaunchUrl = "/swagger/v1/swagger.json";
            public const string Title = "Smart Excel File Analyzer API";
            public const string Description = "API for Smart Excel File Analyzer. Provides interface for uploading and analyzing Excel files (including upload in chunks).";
        }
    }
}