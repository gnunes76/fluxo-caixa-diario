# PostgreSQL com o esquema do sistema embutido (para rodar sem montar arquivos, ex.: TrueNAS).
FROM postgres:16-alpine
COPY init.sql /docker-entrypoint-initdb.d/init.sql
