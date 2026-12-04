# Uma imagem por serviço, escolhida pelo argumento PROJETO.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJETO
WORKDIR /src
COPY Directory.Build.props ./
COPY src/ src/
RUN dotnet publish "src/${PROJETO}/${PROJETO}.csproj" -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG PROJETO
ENV PROJETO=${PROJETO}
WORKDIR /app
COPY --from=build /app .
USER app
ENTRYPOINT ["sh", "-c", "exec dotnet \"$PROJETO.dll\""]
