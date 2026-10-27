# ==========================================
# STAGE 1: Build & Publish Web API
# ==========================================
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Tối ưu hóa Docker layer caching:
# Chỉ copy file .csproj và chạy dotnet restore trước.
# Khi mã nguồn thay đổi nhưng dependencies không đổi, Docker sẽ tái sử dụng cache bước này.
COPY ["LocDang-DepotManagement/LocDang-DepotManagement.csproj", "LocDang-DepotManagement/"]
RUN dotnet restore "LocDang-DepotManagement/LocDang-DepotManagement.csproj"

# Copy toàn bộ mã nguồn của project sau khi restore xong
COPY LocDang-DepotManagement/ LocDang-DepotManagement/

WORKDIR "/src/LocDang-DepotManagement"
RUN dotnet build "LocDang-DepotManagement.csproj" -c Release -o /app/build

# Publish ứng dụng ra thư mục /app/publish
FROM build AS publish
RUN dotnet publish "LocDang-DepotManagement.csproj" -c Release -o /app/publish /p:UseAppHost=false

# ==========================================
# STAGE 2: Runtime Image (Bảo mật & Tối ưu dung lượng)
# ==========================================
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Cấu hình ASP.NET Core lắng nghe cổng 8080 bên trong container
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# Chạy bằng user bảo mật không phải root ('app' user có sẵn trong .NET 8 runtime)
USER app

# Copy artifact đã build từ stage publish
COPY --from=publish /app/publish .

# Khởi chạy ứng dụng Web API
ENTRYPOINT ["dotnet", "LocDang-DepotManagement.dll"]

