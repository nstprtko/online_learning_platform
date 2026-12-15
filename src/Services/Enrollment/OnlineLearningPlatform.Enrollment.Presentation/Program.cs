using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using OnlineLearningPlatform.Enrollment.Application.Enrollments;
using OnlineLearningPlatform.Enrollment.Infrastructure;
using OnlineLearningPlatform.Enrollment.Presentation.ErrorHandling;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.UnmappedMemberHandling =
            JsonUnmappedMemberHandling.Disallow;
    });
builder.Services.AddOpenApi();

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory =
        EnrollmentValidationProblem.Create;
});

builder.Services.AddEnrollmentInfrastructure(builder.Configuration);
builder.Services.AddExceptionHandler<EnrollmentExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<EnrollStudentService>();
builder.Services.AddScoped<CancelEnrollmentService>();
builder.Services.AddScoped<CheckCourseAccessService>();
builder.Services.AddScoped<GetEnrollmentService>();
builder.Services.AddScoped<ListEnrollmentsService>();

var app = builder.Build();

await app.Services.InitializeEnrollmentDatabaseAsync();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program
{
}