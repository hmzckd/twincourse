FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /src
COPY . .
RUN dotnet publish "$PROJECT" -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG ASSEMBLY
WORKDIR /app
COPY --from=build /app .
RUN ln -s "/app/$ASSEMBLY" /app/start
ENTRYPOINT ["/app/start"]
