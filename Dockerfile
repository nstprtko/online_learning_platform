FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY . .
RUN dotnet restore src/Services/Enrollment/OnlineLearningPlatform.Enrollment.Presentation/OnlineLearningPlatform.Enrollment.Presentation.csproj
RUN dotnet publish src/Services/Enrollment/OnlineLearningPlatform.Enrollment.Presentation/OnlineLearningPlatform.Enrollment.Presentation.csproj \
    --configuration ${BUILD_CONFIGURATION} \
    --output /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "OnlineLearningPlatform.Enrollment.Presentation.dll"]
