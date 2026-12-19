using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulse.Admin;
using Pulse.Audit;
using Pulse.Auth;
using Pulse.Common;
using Pulse.Data;
using Pulse.Demo;
using Pulse.Dispatch;
using Pulse.Hospitals;
using Pulse.Kafka;
using Pulse.Notifications;
using Pulse.Orders;
using Pulse.Routing;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 1_048_576;
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing. Add it to user secrets or configuration.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);

builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
    })
    .ConfigureApiBehaviorOptions(o =>
    {
        o.InvalidModelStateResponseFactory = context =>
        {
            var details = new Dictionary<string, string[]>();
            foreach (var (key, value) in context.ModelState)
            {
                if (value is not null && value.Errors.Count > 0)
                {
                    details[key] = value.Errors.Select(e => e.ErrorMessage).ToArray();
                }
            }
            return new BadRequestObjectResult(new ApiError("VALIDATION_FAILED", "Some fields are invalid.", details));
        };
    });

var frontendOrigin = builder.Configuration["Cors:FrontendOrigin"] ?? "http://localhost:5173";

if (builder.Environment.IsProduction() && frontendOrigin == "http://localhost:5173")
{
    throw new InvalidOperationException("Cors 'FrontendOrigin' must be set to the production frontend origin.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy => policy
        .WithOrigins(frontendOrigin)
        .WithMethods("GET", "POST", "PUT", "OPTIONS")
        .WithHeaders("Authorization", "Content-Type", "Idempotency-Key", CsrfMiddleware.HeaderName)
        .AllowCredentials());
});

builder.Services.AddOptions<AuthSessionSettings>()
    .BindConfiguration(AuthSessionSettings.SectionName)
    .Validate(AuthSessionSettings.IsValid, "AuthSession must define a cookie name, timeouts between 1 minute and 365 days, and an absolute timeout longer than the idle timeout.")
    .ValidateOnStart();

var sessionSettings = builder.Configuration
    .GetSection(AuthSessionSettings.SectionName)
    .Get<AuthSessionSettings>() ?? new AuthSessionSettings();

var auth0Authority = builder.Configuration["Auth0:Authority"];
var auth0Audience = builder.Configuration["Auth0:Audience"];
var auth0ClientId = builder.Configuration["Auth0:ClientId"];
var auth0ClientSecret = builder.Configuration["Auth0:ClientSecret"];
var auth0ManagementClientId = builder.Configuration["Auth0:ManagementClientId"];
var auth0ManagementClientSecret = builder.Configuration["Auth0:ManagementClientSecret"];

if (string.IsNullOrWhiteSpace(auth0Authority) || string.IsNullOrWhiteSpace(auth0Audience))
{
    throw new InvalidOperationException("Auth0 'Authority' and 'Audience' must be configured.");
}

if (string.IsNullOrWhiteSpace(auth0ClientId) || string.IsNullOrWhiteSpace(auth0ClientSecret))
{
    throw new InvalidOperationException("Auth0 'ClientId' and 'ClientSecret' must be configured.");
}

if (string.IsNullOrWhiteSpace(auth0ManagementClientId) || string.IsNullOrWhiteSpace(auth0ManagementClientSecret))
{
    throw new InvalidOperationException("Auth0 'ManagementClientId' and 'ManagementClientSecret' must be configured.");
}

var requireHttpsMetadata = builder.Configuration.GetValue("Auth0:RequireHttpsMetadata", true);

if (builder.Environment.IsProduction() && !auth0Authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("Auth0 'Authority' must use HTTPS in production.");
}

if (builder.Environment.IsProduction() && !requireHttpsMetadata)
{
    throw new InvalidOperationException("Auth0 'RequireHttpsMetadata' must be true in production.");
}

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = "BearerOrCookie";
        options.DefaultAuthenticateScheme = "BearerOrCookie";
        options.DefaultChallengeScheme = "BearerOrCookie";
    })
    .AddPolicyScheme("BearerOrCookie", "Bearer or cookie", options =>
    {
        options.ForwardDefaultSelector = context =>
            context.Request.Headers.ContainsKey("Authorization")
                ? JwtBearerDefaults.AuthenticationScheme
                : CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.Authority = auth0Authority;
        options.Audience = auth0Audience;
        options.RequireHttpsMetadata = requireHttpsMetadata;
        options.MapInboundClaims = false;
        options.TokenValidationParameters.RoleClaimType = "roles";
        options.TokenValidationParameters.NameClaimType = "user_name";
        options.TokenValidationParameters.ValidAudience = auth0Audience;
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                if (context.Principal?.Identity is ClaimsIdentity identity)
                {
                    Auth0Claims.Map(identity);
                }

                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json";
                return context.Response.WriteAsJsonAsync(
                    new ApiError("UNAUTHORIZED", "Please sign in to continue."));
            },
            OnForbidden = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                return context.Response.WriteAsJsonAsync(
                    new ApiError("FORBIDDEN", "You do not have access to this."));
            }
        };
    })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.Cookie.Name = sessionSettings.CookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.Path = "/";
        options.Cookie.IsEssential = true;
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(sessionSettings.IdleTimeoutMinutes);
        options.Events = new CookieAuthenticationEvents
        {
            OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json";
                return context.Response.WriteAsJsonAsync(
                    new ApiError("UNAUTHORIZED", "Please sign in to continue."));
            },
            OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                return context.Response.WriteAsJsonAsync(
                    new ApiError("FORBIDDEN", "You do not have access to this."));
            }
        };
    });

builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
    .Configure<DbTicketStore>((options, store) => options.SessionStore = store);

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

var createOrderPermitLimit = builder.Configuration.GetValue("RateLimiting:CreateOrder:PermitLimit", 10);
var createOrderWindowSeconds = builder.Configuration.GetValue("RateLimiting:CreateOrder:WindowSeconds", 60);

if (createOrderPermitLimit < 1 || createOrderWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:CreateOrder values must be positive.");
}

var readOrderPermitLimit = builder.Configuration.GetValue("RateLimiting:ReadOrder:PermitLimit", 60);
var readOrderWindowSeconds = builder.Configuration.GetValue("RateLimiting:ReadOrder:WindowSeconds", 60);

if (readOrderPermitLimit < 1 || readOrderWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:ReadOrder values must be positive.");
}

var cancelOrderPermitLimit = builder.Configuration.GetValue("RateLimiting:CancelOrder:PermitLimit", 10);
var cancelOrderWindowSeconds = builder.Configuration.GetValue("RateLimiting:CancelOrder:WindowSeconds", 60);

if (cancelOrderPermitLimit < 1 || cancelOrderWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:CancelOrder values must be positive.");
}

var signupPermitLimit = builder.Configuration.GetValue("RateLimiting:Signup:PermitLimit", 5);
var signupWindowSeconds = builder.Configuration.GetValue("RateLimiting:Signup:WindowSeconds", 60);

if (signupPermitLimit < 1 || signupWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:Signup values must be positive.");
}

var riderSignupPermitLimit = builder.Configuration.GetValue("RateLimiting:RiderSignup:PermitLimit", 5);
var riderSignupWindowSeconds = builder.Configuration.GetValue("RateLimiting:RiderSignup:WindowSeconds", 60);

if (riderSignupPermitLimit < 1 || riderSignupWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:RiderSignup values must be positive.");
}

var loginPermitLimit = builder.Configuration.GetValue("RateLimiting:Login:PermitLimit", 5);
var loginWindowSeconds = builder.Configuration.GetValue("RateLimiting:Login:WindowSeconds", 60);

if (loginPermitLimit < 1 || loginWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:Login values must be positive.");
}

var forgotPasswordPermitLimit = builder.Configuration.GetValue("RateLimiting:ForgotPassword:PermitLimit", 3);
var forgotPasswordWindowSeconds = builder.Configuration.GetValue("RateLimiting:ForgotPassword:WindowSeconds", 60);

if (forgotPasswordPermitLimit < 1 || forgotPasswordWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:ForgotPassword values must be positive.");
}

var tokenRefreshPermitLimit = builder.Configuration.GetValue("RateLimiting:TokenRefresh:PermitLimit", 60);
var tokenRefreshWindowSeconds = builder.Configuration.GetValue("RateLimiting:TokenRefresh:WindowSeconds", 60);

if (tokenRefreshPermitLimit < 1 || tokenRefreshWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:TokenRefresh values must be positive.");
}

var logoutPermitLimit = builder.Configuration.GetValue("RateLimiting:Logout:PermitLimit", 30);
var logoutWindowSeconds = builder.Configuration.GetValue("RateLimiting:Logout:WindowSeconds", 60);

if (logoutPermitLimit < 1 || logoutWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:Logout values must be positive.");
}

var offerResponsePermitLimit = builder.Configuration.GetValue("RateLimiting:OfferResponse:PermitLimit", 30);
var offerResponseWindowSeconds = builder.Configuration.GetValue("RateLimiting:OfferResponse:WindowSeconds", 60);

if (offerResponsePermitLimit < 1 || offerResponseWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:OfferResponse values must be positive.");
}

var offerCurrentPermitLimit = builder.Configuration.GetValue("RateLimiting:OfferCurrent:PermitLimit", 60);
var offerCurrentWindowSeconds = builder.Configuration.GetValue("RateLimiting:OfferCurrent:WindowSeconds", 60);

if (offerCurrentPermitLimit < 1 || offerCurrentWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:OfferCurrent values must be positive.");
}

var orderStatusPermitLimit = builder.Configuration.GetValue("RateLimiting:OrderStatus:PermitLimit", 30);
var orderStatusWindowSeconds = builder.Configuration.GetValue("RateLimiting:OrderStatus:WindowSeconds", 60);

if (orderStatusPermitLimit < 1 || orderStatusWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:OrderStatus values must be positive.");
}

var riderLocationPermitLimit = builder.Configuration.GetValue("RateLimiting:RiderLocation:PermitLimit", 60);
var riderLocationWindowSeconds = builder.Configuration.GetValue("RateLimiting:RiderLocation:WindowSeconds", 60);

if (riderLocationPermitLimit < 1 || riderLocationWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:RiderLocation values must be positive.");
}

var riderHistoryPermitLimit = builder.Configuration.GetValue("RateLimiting:RiderHistory:PermitLimit", 60);
var riderHistoryWindowSeconds = builder.Configuration.GetValue("RateLimiting:RiderHistory:WindowSeconds", 60);

if (riderHistoryPermitLimit < 1 || riderHistoryWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:RiderHistory values must be positive.");
}

var riderAccountReadPermitLimit = builder.Configuration.GetValue("RateLimiting:RiderAccountRead:PermitLimit", 60);
var riderAccountReadWindowSeconds = builder.Configuration.GetValue("RateLimiting:RiderAccountRead:WindowSeconds", 60);

if (riderAccountReadPermitLimit < 1 || riderAccountReadWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:RiderAccountRead values must be positive.");
}

var riderAccountWritePermitLimit = builder.Configuration.GetValue("RateLimiting:RiderAccountWrite:PermitLimit", 30);
var riderAccountWriteWindowSeconds = builder.Configuration.GetValue("RateLimiting:RiderAccountWrite:WindowSeconds", 60);

if (riderAccountWritePermitLimit < 1 || riderAccountWriteWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:RiderAccountWrite values must be positive.");
}

var hospitalSiteReadPermitLimit = builder.Configuration.GetValue("RateLimiting:HospitalSiteRead:PermitLimit", 60);
var hospitalSiteReadWindowSeconds = builder.Configuration.GetValue("RateLimiting:HospitalSiteRead:WindowSeconds", 60);

if (hospitalSiteReadPermitLimit < 1 || hospitalSiteReadWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:HospitalSiteRead values must be positive.");
}

var hospitalSiteWritePermitLimit = builder.Configuration.GetValue("RateLimiting:HospitalSiteWrite:PermitLimit", 30);
var hospitalSiteWriteWindowSeconds = builder.Configuration.GetValue("RateLimiting:HospitalSiteWrite:WindowSeconds", 60);

if (hospitalSiteWritePermitLimit < 1 || hospitalSiteWriteWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:HospitalSiteWrite values must be positive.");
}

var adminReadPermitLimit = builder.Configuration.GetValue("RateLimiting:AdminRead:PermitLimit", 120);
var adminReadWindowSeconds = builder.Configuration.GetValue("RateLimiting:AdminRead:WindowSeconds", 60);

if (adminReadPermitLimit < 1 || adminReadWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:AdminRead values must be positive.");
}

var adminWritePermitLimit = builder.Configuration.GetValue("RateLimiting:AdminWrite:PermitLimit", 30);
var adminWriteWindowSeconds = builder.Configuration.GetValue("RateLimiting:AdminWrite:WindowSeconds", 60);

if (adminWritePermitLimit < 1 || adminWriteWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:AdminWrite values must be positive.");
}

var notificationsPermitLimit = builder.Configuration.GetValue("RateLimiting:Notifications:PermitLimit", 120);
var notificationsWindowSeconds = builder.Configuration.GetValue("RateLimiting:Notifications:WindowSeconds", 60);

if (notificationsPermitLimit < 1 || notificationsWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:Notifications values must be positive.");
}

var temperatureReportPermitLimit = builder.Configuration.GetValue("RateLimiting:TemperatureReport:PermitLimit", 30);
var temperatureReportWindowSeconds = builder.Configuration.GetValue("RateLimiting:TemperatureReport:WindowSeconds", 60);

if (temperatureReportPermitLimit < 1 || temperatureReportWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:TemperatureReport values must be positive.");
}

var sampleDecisionPermitLimit = builder.Configuration.GetValue("RateLimiting:SampleDecision:PermitLimit", 10);
var sampleDecisionWindowSeconds = builder.Configuration.GetValue("RateLimiting:SampleDecision:WindowSeconds", 60);

if (sampleDecisionPermitLimit < 1 || sampleDecisionWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:SampleDecision values must be positive.");
}

var routingPermitLimit = builder.Configuration.GetValue("RateLimiting:Routing:PermitLimit", 20);
var routingWindowSeconds = builder.Configuration.GetValue("RateLimiting:Routing:WindowSeconds", 60);

if (routingPermitLimit < 1 || routingWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimiting:Routing values must be positive.");
}

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("create-order", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = createOrderPermitLimit,
            Window = TimeSpan.FromSeconds(createOrderWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("read-order", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = readOrderPermitLimit,
            Window = TimeSpan.FromSeconds(readOrderWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("cancel-order", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = cancelOrderPermitLimit,
            Window = TimeSpan.FromSeconds(cancelOrderWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("signup", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = signupPermitLimit,
            Window = TimeSpan.FromSeconds(signupWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("rider-signup", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = riderSignupPermitLimit,
            Window = TimeSpan.FromSeconds(riderSignupWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("login", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = loginPermitLimit,
            Window = TimeSpan.FromSeconds(loginWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("forgot-password", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = forgotPasswordPermitLimit,
            Window = TimeSpan.FromSeconds(forgotPasswordWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("token-refresh", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = tokenRefreshPermitLimit,
            Window = TimeSpan.FromSeconds(tokenRefreshWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("logout", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = logoutPermitLimit,
            Window = TimeSpan.FromSeconds(logoutWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("offer-response", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(RiderPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = offerResponsePermitLimit,
            Window = TimeSpan.FromSeconds(offerResponseWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("offer-current", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(RiderPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = offerCurrentPermitLimit,
            Window = TimeSpan.FromSeconds(offerCurrentWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("order-status", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(RiderPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = orderStatusPermitLimit,
            Window = TimeSpan.FromSeconds(orderStatusWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("rider-location", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(RiderPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = riderLocationPermitLimit,
            Window = TimeSpan.FromSeconds(riderLocationWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("rider-history", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(RiderPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = riderHistoryPermitLimit,
            Window = TimeSpan.FromSeconds(riderHistoryWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("rider-account-read", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(RiderPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = riderAccountReadPermitLimit,
            Window = TimeSpan.FromSeconds(riderAccountReadWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("rider-account-write", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(RiderPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = riderAccountWritePermitLimit,
            Window = TimeSpan.FromSeconds(riderAccountWriteWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("hospital-site-read", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = hospitalSiteReadPermitLimit,
            Window = TimeSpan.FromSeconds(hospitalSiteReadWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("hospital-site-write", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = hospitalSiteWritePermitLimit,
            Window = TimeSpan.FromSeconds(hospitalSiteWriteWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("admin-read", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(AdminPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = adminReadPermitLimit,
            Window = TimeSpan.FromSeconds(adminReadWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("admin-write", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(AdminPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = adminWritePermitLimit,
            Window = TimeSpan.FromSeconds(adminWriteWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("notifications", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(NotificationPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = notificationsPermitLimit,
            Window = TimeSpan.FromSeconds(notificationsWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("temperature-report", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(RiderPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = temperatureReportPermitLimit,
            Window = TimeSpan.FromSeconds(temperatureReportWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("sample-decision", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = sampleDecisionPermitLimit,
            Window = TimeSpan.FromSeconds(sampleDecisionWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("routing", httpContext =>
    {
        return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = routingPermitLimit,
            Window = TimeSpan.FromSeconds(routingWindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((long)Math.Ceiling(retryAfter.TotalSeconds)).ToString(NumberFormatInfo.InvariantInfo);
        }

        await context.HttpContext.Response.WriteAsJsonAsync(
            new ApiError("RATE_LIMITED", "Too many attempts. Please try again later."), cancellationToken);
    };
});

builder.Services.AddOptions<OrderSettings>()
    .BindConfiguration(OrderSettings.SectionName)
    .Validate(OrderSettings.IsValid, "OrderSettings must define non-negative fees, a positive multiplier for every priority, a deadline between 1 and 2880 minutes for every priority, and a valid temperature range between -50 and 50 °C.")
    .ValidateOnStart();

builder.Services.AddOptions<DemoSettings>()
    .BindConfiguration(DemoSettings.SectionName)
    .Validate(DemoSettings.IsValid, "DemoSettings must define at least one rider with an email and phone number when rider seeding is enabled.")
    .ValidateOnStart();

builder.Services.AddOptions<DemoSimulationSettings>()
    .BindConfiguration(DemoSimulationSettings.SectionName)
    .Validate(DemoSimulationSettings.IsValid, "DemoSimulationSettings must define valid poll, batch, and delay values.")
    .ValidateOnStart();

builder.Services.AddOptions<DispatchSettings>()
    .BindConfiguration(DispatchSettings.SectionName)
    .Validate(DispatchSettings.IsValid, "DispatchSettings must define an offer expiry between 10 and 3600 seconds, a re-offer delay between 1 and 3600 seconds, a poll interval between 1 and 60 seconds, and a batch size between 1 and 500.")
    .ValidateOnStart();

builder.Services.AddOptions<NotificationSettings>()
    .BindConfiguration(NotificationSettings.SectionName)
    .Validate(NotificationSettings.IsValid, "NotificationSettings must define a poll interval between 1 and 60 seconds and a batch size between 1 and 500.")
    .ValidateOnStart();

builder.Services.AddOptions<KafkaSettings>()
    .BindConfiguration(KafkaSettings.SectionName)
    .Validate(KafkaSettings.IsValid, "KafkaSettings must define a broker, topic, client id, username, password, and CA path when enabled, a poll interval between 1 and 60 seconds, a batch size between 1 and 500, and a message timeout between 1000 and 60000 milliseconds.")
    .ValidateOnStart();

builder.Services.AddOptions<EmailSettings>()
    .BindConfiguration(EmailSettings.SectionName)
    .Validate(EmailSettings.IsValid, "EmailSettings must define valid attempt, retry, batch, and timeout values, and a Resend key and from address when email is enabled.")
    .ValidateOnStart();

builder.Services.AddOptions<OpenRouteServiceSettings>()
    .BindConfiguration(OpenRouteServiceSettings.SectionName)
    .Validate(OpenRouteServiceSettings.IsValid, "OpenRouteService must define an absolute HTTP base URL and a timeout between 1 and 30 seconds.")
    .ValidateOnStart();

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<DbTicketStore>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<AuditWriter>();
builder.Services.AddScoped<OrdersService>();
builder.Services.AddScoped<HospitalSiteService>();
builder.Services.AddScoped<OfferClosure>();
builder.Services.AddScoped<OfferService>();
builder.Services.AddScoped<DispatchService>();
builder.Services.AddScoped<RiderService>();
builder.Services.AddScoped<SignupService>();
builder.Services.AddScoped<PasswordResetService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddHttpClient<Auth0AdminClient>(client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddHttpClient<LoginService>(client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddHttpClient<RouteService>((sp, client) =>
{
    var routing = sp.GetRequiredService<IOptions<OpenRouteServiceSettings>>().Value;
    client.BaseAddress = new Uri(routing.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(routing.TimeoutSeconds);
});
builder.Services.AddHttpClient<ResendEmailSender>((sp, client) =>
{
    var email = sp.GetRequiredService<IOptions<EmailSettings>>().Value;
    client.Timeout = TimeSpan.FromSeconds(email.TimeoutSeconds);
});
builder.Services.AddHostedService<SessionCleanupWorker>();
builder.Services.AddHostedService<DemoDataSeeder>();
builder.Services.AddHostedService<DemoRiderSimulationWorker>();
builder.Services.AddHostedService<DispatchWorker>();
builder.Services.AddHostedService<NotificationWorker>();
builder.Services.AddHostedService<OutboxPublisherWorker>();

builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseExceptionHandler();
if (app.Environment.IsProduction())
{
    app.UseHsts();
}
app.UseCors("frontend");
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseMiddleware<LoginSessionRotationMiddleware>();
app.UseMiddleware<CsrfMiddleware>();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();

static string PartitionKey(HttpContext httpContext)
{
    return httpContext.User.FindFirstValue("hospital_id")
        ?? httpContext.Connection.RemoteIpAddress?.ToString()
        ?? "unknown";
}

static string RiderPartitionKey(HttpContext httpContext)
{
    return httpContext.User.FindFirstValue("pulse_user_id")
        ?? httpContext.Connection.RemoteIpAddress?.ToString()
        ?? "unknown";
}

static string NotificationPartitionKey(HttpContext httpContext)
{
    return httpContext.User.FindFirstValue("hospital_id")
        ?? httpContext.User.FindFirstValue("pulse_user_id")
        ?? httpContext.Connection.RemoteIpAddress?.ToString()
        ?? "unknown";
}

static string AdminPartitionKey(HttpContext httpContext)
{
    return httpContext.User.FindFirstValue("pulse_user_id")
        ?? httpContext.Connection.RemoteIpAddress?.ToString()
        ?? "unknown";
}

public partial class Program { }
