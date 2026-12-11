using Helpdesk.Api;
using Helpdesk.Api.Authentication;
using Helpdesk.Api.Errors;
using Helpdesk.Api.OpenApi;
using Helpdesk.Application;
using Helpdesk.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddHelpdeskApi();
builder.AddHelpdeskSwagger();
builder.Services.AddHelpdeskAuthentication();
builder.Services.AddHelpdeskApplication();
builder.Services.AddHelpdeskInfrastructure();

var app = builder.Build();
await app.InitializeHelpdeskAsync();

app.UseMiddleware<ApiExceptionMiddleware>();
app.UseStatusCodePages(context => ApiProblems.WriteAsync(context.HttpContext, context.HttpContext.Response.StatusCode));
app.UseHelpdeskSwagger();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers().RequireAuthorization();
app.MapHelpdeskLiveness();

app.Run();
