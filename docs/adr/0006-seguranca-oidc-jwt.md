# ADR-0006 – OAuth2/OIDC com JWT; gateway e WAF na borda

**Situação:** Aceita

## Contexto
Os dados são financeiros e por comerciante. As APIs serão consumidas por aplicativos e, no futuro, por integrações (PDV, banco).

## Decisão
- Autenticação delegada a um **provedor de identidade OIDC** externo; as APIs só **validam** o JWT (assinatura, emissor, público, validade).
- O `comercianteId` é lido do token (`sub`), nunca do corpo ou da URL → isolamento entre comerciantes.
- Na borda: **gateway de APIs** (ex.: Apigee) com limite de requisições, e **WAF** (ex.: Cloud Armor).
- TLS em todo o tráfego; segredos em cofre (Secret Manager).
- Para rodar localmente, a API de Lançamentos expõe `POST /dev/token` **apenas no ambiente Development**, assinando tokens com uma chave de teste.

## Alternativas consideradas
| Alternativa | Por que não |
|---|---|
| Login próprio (usuário/senha nas APIs) | Reinventa identidade, aumenta a superfície de ataque. |
| Chave de API fixa por cliente | Sem expiração nem identidade do usuário; aceitável só para integração máquina-a-máquina, e mesmo assim via OAuth2 *client credentials*. |
| Keycloak no Docker Compose | Realista, mas pesado para a demonstração; a troca é só de configuração (`Jwt:Authority`). |

## Consequências
- (+) Nenhuma senha no sistema; troca de provedor por configuração.
- (−) Dependência do provedor de identidade para emitir tokens (não para validá-los: a validação usa chaves públicas em cache).
