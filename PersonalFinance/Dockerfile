FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY PersonalFinance.csproj .
RUN dotnet restore
COPY Controllers/ Controllers/
COPY Data/ Data/
COPY Services/ Services/
COPY wwwroot/ wwwroot/
COPY Program.cs appsettings.json ./
RUN dotnet publish -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/ .
ENV ConnectionStrings__Finance="Data Source=/tmp/finance.db;Foreign Keys=True"
USER app
EXPOSE 10000
CMD ["sh", "-c", "exec dotnet PersonalFinance.dll --urls http://0.0.0.0:${PORT:-10000}"]
