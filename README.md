# BurgerPix

[![CI](https://github.com/luanrennanb15/burgerpix/actions/workflows/ci.yml/badge.svg)](https://github.com/luanrennanb15/burgerpix/actions/workflows/ci.yml)

Aplicação full stack de pedidos para uma hamburgueria, com pagamento via **Pix** integrado ao gateway **Juntos Se Faz** (ambiente de staging).

O cliente monta a comanda no cardápio, cria uma conta, fecha o pedido e recebe um Pix (QR Code e "copia e cola"). A tela do pedido acompanha o status do pagamento em tempo real e mostra o histórico de cada mudança.

> **Aplicação no ar:** https://burgerpix-web.onrender.com
>
> **API (Swagger):** https://burgerpix-api.onrender.com/swagger
>
> Hospedada no plano gratuito do Render: depois de 15 minutos sem acesso a API "dorme", e o primeiro acesso seguinte pode levar cerca de 1 minuto.

---

## Sumário

- [Objetivo](#objetivo)
- [Funcionalidades](#funcionalidades)
- [Permissões e autenticação](#permissões-e-autenticação)
- [Tecnologias](#tecnologias)
- [Arquitetura](#arquitetura)
- [Gateway escolhido e integração](#gateway-escolhido-e-integração)
- [Como rodar localmente](#como-rodar-localmente)
- [Variáveis de ambiente](#variáveis-de-ambiente)
- [Documentação da API](#documentação-da-api)
- [Testes](#testes)
- [Segurança](#segurança)
- [Deploy](#deploy)
- [Decisões e limitações](#decisões-e-limitações)
- [Uso de inteligência artificial](#uso-de-inteligência-artificial)

---

## Objetivo

Mostrar um fluxo de pagamento completo e confiável, de ponta a ponta:

1. o cliente escolhe os produtos;
2. o servidor calcula o valor (o front nunca define o preço cobrado);
3. a API cria a cobrança Pix no gateway e guarda o vínculo no banco;
4. o status do pagamento muda (simulação, webhook, consulta ou vencimento do prazo);
5. o pedido reflete o resultado, e o cliente pode tentar de novo se o pagamento falhar.

## Funcionalidades

**Cliente (front-end)**
- Cardápio por categoria com comanda lateral (carrinho salvo no navegador).
- Cadastro e login com JWT; o checkout exige login e volta para o carrinho depois de entrar.
- Formulário de entrega ou retirada, com validação em tempo real (telefone com máscara, endereço obrigatório só na entrega).
- Tela do Pix com QR Code, "copia e cola" com botão de copiar e contagem regressiva até expirar.
- Status atualizado automaticamente a cada 3 s enquanto o Pix está pendente, com carimbo "PAGO", "RECUSADO" etc. na comanda.
- **Painel do operador** (só para o papel Operador): lista os Pix de todos os clientes e faz o papel do banco no ambiente de testes, mandando o gateway aprovar, recusar ou expirar cada cobrança, ou consultando o status no gateway. O cliente nunca aprova o próprio pagamento.
- Gerar novo Pix quando o anterior foi recusado, falhou ou expirou; cancelar pedido não pago.
- Histórico de pedidos paginado e linha do tempo de cada pagamento.
- Mensagens de erro claras (campo a campo quando a API devolve erro de validação), estados de carregamento e layout responsivo.

**API (back-end)**
- Criação e consulta de pedidos e pagamentos, com preços e taxa de entrega calculados no servidor.
- Dois papéis de usuário (Cliente e Operador) com autorização por política no JWT.
- Integração com o Juntos Se Faz: criar Pix, consultar, aprovar/recusar/expirar (staging), cancelar e registrar webhook.
- **Webhook** com validação de assinatura HMAC-SHA256, idempotente e resistente a eventos fora de ordem.
- Máquina de estados do pagamento com histórico (auditoria) de toda mudança de status.
- Job em segundo plano que expira Pix não pagos após 15 minutos.
- Validação de entrada, erros padronizados em ProblemDetails (RFC 9457), rate limiting, health check e OpenAPI/Swagger.

**Regras de negócio**
- Entrega custa R$ 7,90 e é grátis a partir de R$ 80,00 de subtotal; retirada não tem taxa.
- Até 20 unidades por produto e 50 itens por pedido.
- O Pix vale 15 minutos.
- Só um pagamento pendente por pedido. Pedido pago não pode ser cancelado.
- Cada usuário só vê os próprios pedidos (consultas sempre filtram pelo usuário do token; pedido de outra pessoa responde 404).

## Permissões e autenticação

| Papel | Como é criado | O que pode fazer |
|---|---|---|
| **Cliente** | Cadastro pelo site | Fazer pedidos, ver e cancelar **os próprios** pedidos e acompanhar os pagamentos |
| **Operador** | Só por configuração do servidor (`Operator__Email` e `Operator__Password`), criado ao subir a API | Tudo do cliente + o **Painel do operador** (`/api/operator/*`) |

- **Não existe cadastro de operador pelo site.** O papel vem da configuração do servidor, então nenhum cliente consegue se promover.
- O papel vai no JWT (claim `role`), e as rotas do operador exigem a política `operator`: um cliente recebe **403**, e quem não está logado recebe **401**, os dois em formato ProblemDetails.
- Esconder o painel no front é só conveniência. Quem garante a permissão é a API.
- **Senhas:** hash PBKDF2-HMAC-SHA512 (o `PasswordHasher` do ASP.NET Core Identity) com **210.000 iterações**, o mínimo recomendado pela OWASP para SHA-512 (o padrão do .NET é 100.000). Hashes antigos são refeitos com a configuração nova no próximo login.
- **Bloqueio de conta:** depois de **5 senhas erradas seguidas**, a conta fica bloqueada por **15 minutos** (resposta 423). Isso complementa o limite por IP do login, que sozinho não pega quem tenta várias senhas trocando de IP.

**Como testar localmente:** com `Operator__Email` e `Operator__Password` no `.env`, entre com essa conta e abra **Painel do operador** no menu. Para ver o fluxo completo, faça o pedido como cliente numa janela e aprove como operador em outra janela anônima.

## Tecnologias

| Camada | Tecnologias |
|---|---|
| Back-end | C# / .NET 10, ASP.NET Core Web API (controllers), Entity Framework Core 10, Npgsql |
| Banco de dados | PostgreSQL 17 |
| Autenticação | JWT Bearer, senhas com `PasswordHasher` do ASP.NET Core Identity (PBKDF2) |
| Documentação | OpenAPI (Microsoft.AspNetCore.OpenApi) + Swagger UI |
| Testes (API) | xUnit, WebApplicationFactory, EF Core InMemory |
| Front-end | React 19, TypeScript, Vite, React Router, TanStack Query, React Hook Form + Zod, qrcode.react, Sonner |
| Testes (front) | Vitest + Testing Library |
| Infra | Docker, Docker Compose, nginx, Render (blueprint de deploy) |

## Arquitetura

```
burgerpix/
├── backend/
│   ├── src/BurgerPix.Api/
│   │   ├── Controllers/     # Rotas HTTP (finas: validam a entrada e chamam os serviços)
│   │   ├── Services/        # Regras de negócio (pedidos, pagamentos, autenticação)
│   │   ├── Domain/          # Entidades e a máquina de estados do pagamento
│   │   ├── Gateway/         # Cliente do Juntos Se Faz, modelos, erros e assinatura do webhook
│   │   ├── Data/            # DbContext, mapeamento das tabelas, cardápio inicial e migrations
│   │   ├── Contracts/       # DTOs de entrada/saída (a API nunca expõe as entidades)
│   │   ├── Auth/            # Emissão e leitura do JWT
│   │   ├── Background/      # Jobs: expiração de Pix e registro do webhook
│   │   ├── Errors/          # Exceções da aplicação e handler global (ProblemDetails)
│   │   └── Infrastructure/  # Rate limiting, OpenAPI, connection string, migrations
│   └── tests/BurgerPix.Tests/
│       ├── Unit/            # Domínio, regras de preço, cliente do gateway, assinatura
│       └── Integration/     # API inteira em memória com um gateway falso
├── frontend/
│   └── src/
│       ├── api/             # Cliente HTTP, tipos e endpoints
│       ├── auth/, cart/     # Estado global (sessão e comanda)
│       ├── components/      # Comanda (ticket), carimbo, cabeçalho, campos...
│       └── pages/           # Cardápio, checkout, pedido/Pix, histórico, login/cadastro
├── scripts/                 # Simulação de webhook assinado (PowerShell e Bash)
├── docker-compose.yml
└── render.yaml
```

O back-end é um único projeto organizado por responsabilidade. Para o tamanho do desafio, separar em várias bibliotecas (Clean Architecture completa) traria mais cerimônia do que benefício. O ponto de extensão que importa está isolado: a interface `IPaymentGateway`. Trocar de gateway, ou usar um falso nos testes, não mexe nas regras de negócio.

### Fluxo do pagamento

```mermaid
sequenceDiagram
    participant F as Cliente (React)
    participant O as Operador (React)
    participant A as API (.NET)
    participant D as PostgreSQL
    participant G as Juntos Se Faz (staging)

    F->>A: POST /api/orders (itens + dados de entrega)
    A->>D: busca preços, salva pedido e pagamento "pending"
    A->>G: POST /pix (amount, reference, metadata)
    G-->>A: 201 { id, status: "pending", pix_code }
    A->>D: salva id da cobrança e código Pix
    A-->>F: 201 pedido + Pix
    loop a cada 3 s enquanto pendente
        F->>A: GET /api/orders/{id}
    end
    alt Operador simula o banco (staging)
        O->>A: POST /api/operator/payments/{id}/simulate { action: "approve" }
        A->>G: POST /pix/{id}/approve
        G-->>A: { status: "approved" }
    else Webhook
        G->>A: POST /api/webhooks/juntosefaz (assinado com HMAC)
    else Prazo vencido
        A->>G: POST /pix/{id}/expire (job em segundo plano)
    end
    A->>D: valida a transição, grava o evento e atualiza o pedido
```

### Máquina de estados do pagamento

```
pending ──► approved ──► refunded
   │
   ├──► declined  ┐
   ├──► failed    ├─► o pedido fica "pagamento não concluído" e o cliente pode gerar um novo Pix
   ├──► expired   ┘
   └──► cancelled ──► pedido cancelado
```

Toda mudança passa por `Payment.ChangeStatus`, que recusa transições inválidas, grava um `PaymentEvent` (de, para, origem, detalhe, data) e atualiza o status do pedido.

## Gateway escolhido e integração

**Gateway:** [Juntos Se Faz](https://www.juntosefaz.com.br/gateway), API v1, ambiente de **staging**.

**Por que ele:** tem cadastro próprio e ambiente de testes liberado na hora, com documentação técnica pública. A Pagsmile exige contato comercial, contrato e KYC para liberar o acesso, o que não cabe no prazo do desafio.

### Como a integração funciona

O cliente HTTP fica em [`Gateway/JuntosSeFazGateway.cs`](backend/src/BurgerPix.Api/Gateway/JuntosSeFazGateway.cs) e é registrado com `AddHttpClient`. A URL base, o timeout e o header `Authorization: Bearer <token>` vêm das variáveis de ambiente.

| Operação no BurgerPix | Chamada ao gateway |
|---|---|
| Criar o Pix de um pedido | `POST /pix` com `amount`, `currency`, `method: "pix"`, `reference` (id do nosso pagamento), `name`, `email`, `metadata` |
| Consultar status ("Consultar status no gateway") | `GET /pix/{id}` |
| Simular aprovação / recusa / expiração | `POST /pix/{id}/approve`, `/decline`, `/expire` |
| Cancelar pedido | `POST /pix/{id}/cancel` |
| Expirar Pix vencido (job) | `POST /pix/{id}/expire` |
| Registrar webhook (opcional, ao subir a API) | `POST /webhooks` com `url` |

**Tratamento de erros do gateway** (convertidos em `GatewayException` tipada):

| Resposta do gateway | Significado | O que a API faz |
|---|---|---|
| 401 `invalid_token` | Token ausente ou inválido | Loga como erro de configuração e responde 502 com mensagem genérica |
| 422 `invalid_amount` / outros 4xx | Dados recusados | 502 |
| 429 | Limite de 120 req/min | 503 com `Retry-After` |
| 5xx, 503 `sandbox_unavailable`, falha de rede | Gateway indisponível | 503 |
| Sem resposta em 15 s | Timeout | 504 |

Se o gateway falhar **na criação** do Pix, o pedido continua salvo com o pagamento em `failed`, e o cliente vê o botão "Gerar novo Pix". O pagamento é gravado **antes** da chamada ao gateway, então nunca existe cobrança no gateway sem registro no nosso banco.

### Particularidades do staging e como foram tratadas

A documentação do staging mostra três pontos que mudaram o desenho da solução:

1. **O staging é simulado.** O `pix_code` devolvido não pode ser pago de verdade. Por isso existe o **Painel do operador** (ativado por `Gateway__EnableSimulation`), que faz o papel do banco chamando as ações `approve`, `decline` e `expire` do próprio gateway.
2. **O `GET /pix/{id}` não consulta um registro real:** ele só devolve o id recebido com status `pending`. Por isso **o nosso banco é a fonte da verdade do status**. A consulta ao gateway existe (`GET /api/payments/{id}?sync=true`) e só aplica o resultado quando ele representa uma transição válida.
3. **O gateway não valida transições** (dá para "aprovar" algo já recusado). A validação fica do nosso lado, na máquina de estados.

### Webhook

- Endpoint: `POST /api/webhooks/juntosefaz`.
- A documentação do staging lista o recurso `webhooks`, mas não documenta o formato da entrega nem a assinatura. Implementei a validação mais comum do mercado: **HMAC-SHA256** do corpo cru com um segredo compartilhado (`Gateway__WebhookSecret`), no header `X-Webhook-Signature: sha256=<hex>`, comparado em tempo constante.
- Corpo esperado: `{ "id": "pix_...", "type": "pix", "status": "approved" }`.
- É **idempotente**: o mesmo evento duas vezes responde `duplicate`, e um evento atrasado (ex.: `declined` depois de `approved`) responde `ignored` sem alterar nada.
- Para testar localmente, os scripts em `scripts/` montam e assinam a requisição:

```powershell
# Windows (PowerShell), com a API rodando em http://localhost:5080
.\scripts\simular-webhook.ps1 -GatewayId pix_xxxxxxxxxxxxxxxx -Status approved
```

```bash
# Linux/macOS
./scripts/simular-webhook.sh pix_xxxxxxxxxxxxxxxx approved
```

O `gatewayId` aparece na resposta de `GET /api/orders/{id}` (campo `currentPayment.gatewayId`).

## Como rodar localmente

### Pré-requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Node.js 22+](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (para o banco ou para subir tudo)
- Token de staging do Juntos Se Faz ([criar conta](https://www.juntosefaz.com.br/gateway/conta))

### 1. Configurar as variáveis

```bash
cp .env.example .env
```

Abra o `.env` e preencha pelo menos `Gateway__Token`, `Gateway__WebhookSecret` e `Jwt__Secret`.

### Opção A: tudo com Docker Compose

```bash
docker compose up --build
```

| Serviço | Endereço |
|---|---|
| Aplicação | http://localhost:3000 |
| API / Swagger | http://localhost:5080/swagger |
| PostgreSQL | localhost:5432 |

### Opção B: rodando cada parte (melhor para desenvolver)

```bash
# 1. Banco
docker compose up -d db

# 2. API (aplica as migrations e cria o cardápio automaticamente ao iniciar)
cd backend
dotnet run --project src/BurgerPix.Api
# Swagger: http://localhost:5080/swagger

# 3. Front-end (em outro terminal)
cd frontend
npm install
npm run dev
# http://localhost:5173
```

Em desenvolvimento, a API lê o `.env` da raiz automaticamente e o Vite encaminha `/api` para `http://localhost:5080`.

### Testando o fluxo

1. Adicione itens no cardápio e clique em **Fechar pedido**.
2. Crie uma conta (senha com 8+ caracteres, letras e números).
3. Preencha os dados e clique em **Gerar Pix**.
4. Numa janela anônima, entre com a conta de operador (`Operator__Email` / `Operator__Password`), abra o **Painel do operador** e aprove, recuse ou expire o Pix.
5. Volte à janela do cliente: o carimbo e o histórico mudam sozinhos. Se recusar ou expirar, use **Gerar novo Pix**.

## Variáveis de ambiente

Todas ficam no `.env` (fora do Git). O `.env.example` traz um modelo comentado. No ASP.NET Core, `__` (dois sublinhados) separa seções: `Gateway__Token` vira `Gateway:Token`.

| Variável | Obrigatória | Descrição |
|---|---|---|
| `Gateway__Token` | Sim | Token Bearer de staging do Juntos Se Faz |
| `Gateway__WebhookSecret` | Para webhooks | Segredo da assinatura HMAC dos webhooks |
| `Gateway__WebhookPublicUrl` | Não | URL pública do webhook; se preenchida, é registrada no gateway ao subir |
| `Gateway__EnableSimulation` | Não (padrão `true`) | Mostra o painel de simulação |
| `Gateway__BaseUrl` | Não | Padrão `https://www.juntosefaz.com.br/gateway/api/v1` |
| `Operator__Email` | Para testar o fluxo | E-mail da conta de operador criada ao subir a API |
| `Operator__Password` | Para testar o fluxo | Senha do operador (mínimo de 12 caracteres) |
| `Jwt__Secret` | Sim | Chave do JWT, mínimo de 32 caracteres |
| `ConnectionStrings__Default` | Sim* | Conexão do PostgreSQL no formato Npgsql |
| `DATABASE_URL` | Sim* | Alternativa no formato `postgres://usuario:senha@host:porta/banco` (Render, Supabase) |
| `Cors__Origins` | Não | Origens do front permitidas, separadas por vírgula |
| `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_DB` | Docker | Usuário, senha e banco do container PostgreSQL |
| `VITE_API_URL` (front) | Não | URL da API quando front e API estão em domínios diferentes |

\* Uma das duas.

A API **valida a configuração ao iniciar**: se faltar o token do gateway ou o segredo do JWT, ela não sobe e informa qual variável configurar.

## Documentação da API

Com a API rodando, a documentação interativa fica em **`/swagger`** (o documento OpenAPI fica em `/openapi/v1.json`). Para testar rotas protegidas, faça login, copie o `token` e clique em **Authorize**.

| Método | Rota | Auth | Descrição |
|---|---|---|---|
| POST | `/api/auth/register` | — | Cria conta e devolve o token |
| POST | `/api/auth/login` | — | Login |
| GET | `/api/auth/me` | JWT | Usuário logado |
| GET | `/api/products` | — | Cardápio |
| GET | `/api/config` | — | Configurações públicas para o front (simulação ativa, prazo do Pix) |
| POST | `/api/orders` | JWT | Cria pedido e gera o Pix |
| GET | `/api/orders?page=1&pageSize=10` | JWT | Histórico de pedidos |
| GET | `/api/orders/{id}` | JWT | Pedido com itens, pagamento atual e histórico |
| POST | `/api/orders/{id}/payments` | JWT | Gera novo Pix (após recusa, falha ou expiração) |
| POST | `/api/orders/{id}/cancel` | JWT | Cancela pedido não pago (e a cobrança no gateway) |
| GET | `/api/payments/{id}?sync=true` | JWT | Consulta pagamento (com `sync=true`, consulta também o gateway) |
| GET | `/api/operator/payments?status=pending` | Operador | Pagamentos de todos os clientes (filtro de status opcional) |
| POST | `/api/operator/payments/{id}/simulate` | Operador | Simula `approve`, `decline` ou `expire` no staging do gateway |
| POST | `/api/operator/payments/{id}/sync` | Operador | Consulta o status da cobrança no gateway |
| POST | `/api/webhooks/juntosefaz` | HMAC | Webhook do gateway |
| GET | `/health` | — | Health check (inclui o banco) |

Erros seguem o padrão **ProblemDetails**, por exemplo:

```json
{
  "title": "Dados inválidos",
  "status": 400,
  "detail": "Corrija os campos destacados e tente novamente.",
  "errors": { "address": ["Informe o endereço para entrega."] },
  "traceId": "00-..."
}
```

## Testes

```bash
cd backend && dotnet test     # xUnit: unitários + integração
cd frontend && npm test       # Vitest
```

**Back-end**
- *Unitários:* máquina de estados (transições válidas e inválidas, idempotência, evento atrasado), regras de taxa de entrega, formato do código do pedido, cliente do gateway com `HttpMessageHandler` falso (JSON enviado, URL, mapeamento de status e de cada tipo de erro, timeout), assinatura do webhook e conversão de `DATABASE_URL`.
- *Integração:* a API inteira sobe em memória (`WebApplicationFactory` + EF InMemory + gateway falso + relógio controlável). Cobrem cadastro/login, validação, cálculo do total no servidor, falha do gateway com nova tentativa, simulação pelo operador, cancelamento, isolamento entre usuários, histórico paginado, expiração pelo job e webhook (assinatura válida e inválida, duplicado, fora de ordem).
- *Segurança:* cliente recebe 403 no painel do operador e não consegue aprovar pagamento, visitante recebe 401, a conta de operador é criada pela configuração, a conta bloqueia na 5ª senha errada e libera depois de 15 minutos, e o hash usa 210.000 iterações (o teste lê o número gravado dentro do hash).

**Front-end:** regras do carrinho (soma em centavos, limites, leitura segura do `localStorage`), formatação (moeda, telefone, contagem regressiva), cliente HTTP (leitura de ProblemDetails e erro de rede), o componente de quantidade e a rota protegida por papel.

**CI:** o GitHub Actions (`.github/workflows/ci.yml`) roda o build, o lint e todos os testes do back-end e do front-end a cada push e Pull Request. O selo no topo deste README mostra o resultado.

## Segurança

- **Credenciais fora do código:** token do gateway, segredo do webhook, chave do JWT e senha do banco vêm de variáveis de ambiente. `.env` está no `.gitignore`; só o `.env.example` vai para o repositório.
- **Senhas** com hash PBKDF2-HMAC-SHA512 e 210.000 iterações (OWASP), nunca salvas em texto. Login com mensagem genérica para não revelar quais e-mails existem, e bloqueio de 15 minutos após 5 senhas erradas.
- **Permissões por papel** (Cliente e Operador) checadas na API: aprovar pagamento de teste é exclusivo do operador.
- **JWT** com emissor, audiência, assinatura e validade verificados.
- **Autorização por dono:** toda consulta de pedido ou pagamento filtra pelo usuário do token.
- **Preço calculado no servidor:** o front manda só `productId` e `quantidade`.
- **Webhook** autenticado por HMAC-SHA256 com comparação em tempo constante e limite de 32 KB no corpo.
- **Rate limiting:** 10 req/min por IP em login/cadastro (contra força bruta), 20 req/min por usuário em pedidos e simulações (também protege o limite de 120 req/min do gateway).
- **CI** rodando todos os testes a cada mudança, antes do merge no `main`.
- **Validação** de entrada com DataAnnotations e `IValidatableObject` no back, e Zod no front.
- **Erros sem vazamento:** o cliente recebe ProblemDetails sem stack trace; o detalhe técnico vai para o log com `traceId`.
- **Concorrência otimista** no pagamento: webhook e simulação simultâneos não sobrescrevem um ao outro.
- Cabeçalhos `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` e HSTS (em produção), CORS restrito às origens configuradas, container da API rodando sem root.

## Deploy

A aplicação está publicada no Render, a partir da branch `main`:

| Serviço | Endereço |
|---|---|
| Site | https://burgerpix-web.onrender.com |
| API / Swagger | https://burgerpix-api.onrender.com/swagger |
| Health check | https://burgerpix-api.onrender.com/health |

O banco PostgreSQL gratuito do Render expira 30 dias após a criação (criado em 30/11/2026).

Para publicar a sua própria cópia, o repositório tem um **Blueprint do Render** (`render.yaml`) que cria o PostgreSQL, a API (Docker) e o front (site estático):

1. No Render: **New > Blueprint** e selecione este repositório.
2. Preencha as variáveis pedidas: `Gateway__Token`; `Cors__Origins` (URL do front, ex.: `https://burgerpix-web.onrender.com`); `VITE_API_URL` no front (URL da API); e, opcionalmente, `Gateway__WebhookPublicUrl`.
3. `Jwt__Secret` e `Gateway__WebhookSecret` são gerados automaticamente, e `DATABASE_URL` vem do banco criado.
4. Defina `Operator__Email` e `Operator__Password` no serviço da API para ter a conta de operador. As credenciais do operador do ambiente publicado foram enviadas aos avaliadores por e-mail, não ficam no repositório.

> No plano gratuito do Render, a API "dorme" depois de um tempo sem uso; a primeira requisição pode levar alguns segundos.

## Decisões e limitações

- **Polling em vez de WebSocket/SSE** na tela do Pix: simples, robusto e suficiente para um status que muda poucas vezes. O polling para assim que o pagamento sai de `pending`.
- **Token JWT de 2 horas no `localStorage`, sem refresh token:** prático para uma SPA separada da API, mas um token roubado por XSS vale até expirar, e "Sair" só apaga o token do navegador. O próximo passo para produção seria um access token curto (cerca de 15 minutos) com refresh token em cookie `HttpOnly` + `SameSite`, rotacionado e revogado no logout. Ficou de fora porque exige mudar o front, o back e o deploy (cookies entre os domínios do site e da API no Render), e o desafio valoriza uma entrega simples e completa.
- **Migrations aplicadas ao iniciar a API:** cômodo para o desafio. Em produção, aplicaria no pipeline de deploy.
- **Webhook:** como o staging não documenta a entrega, o formato e a assinatura são uma decisão minha (descrita acima). Com a documentação de produção, só o `WebhooksController` e o `WebhookSignature` mudariam.
- **Sem painel administrativo:** fora do escopo; os pedidos são do ponto de vista do cliente.

## Uso de inteligência artificial

Conforme pedido no desafio, segue como a IA foi usada.

**Ferramenta:** Claude (Anthropic), pelo aplicativo Claude, em modo agente (com acesso a um ambiente de desenvolvimento para escrever código, rodar testes e tirar screenshots).

**Em quais etapas**

| Etapa | Como a IA ajudou |
|---|---|
| Análise do desafio | Leitura da documentação dos dois gateways e comparação. Daí veio a escolha do Juntos Se Faz, por ter staging de acesso imediato, e a identificação das particularidades do staging (status simulado, `GET` que não consulta registro, ausência de validação de transições). |
| Arquitetura | Proposta da estrutura do back-end e do front, da máquina de estados do pagamento e da estratégia "banco como fonte da verdade". |
| Código do back-end | Geração de entidades, DbContext, serviços, controllers, cliente do gateway, webhook com HMAC, job de expiração, rate limiting, tratamento global de erros e configuração do JWT/OpenAPI. |
| Testes | Geração dos testes unitários e de integração (xUnit) e dos testes do front (Vitest). |
| Front-end | Geração das telas em React/TypeScript, do cliente HTTP, dos formulários com validação e da identidade visual ("comanda" de papel com carimbo de status). As telas foram revisadas por screenshots em desktop e celular, e ajustadas. |
| Infra e documentação | Dockerfiles, Docker Compose, nginx, blueprint do Render, scripts de webhook e este README. |
| Revisão de segurança | Revisão do projeto com foco em mercado: papéis Cliente/Operador, painel do operador, 210 mil iterações no hash (conferido na recomendação atual da OWASP), bloqueio de conta e CI no GitHub Actions. |

**Finalidade:** acelerar a implementação dentro do prazo de 3 dias úteis e usar a IA como par de programação para revisar decisões de segurança e de tratamento de erros.

**Revisão, validação e testes feitos por mim**

- Compilei o back-end na minha máquina (`dotnet build`) e, com ajuda da IA, corrigi os avisos de pacotes com vulnerabilidade conhecida atualizando as dependências.
- Rodei os testes automatizados do back-end (`dotnet test`): 61 testes passando.
- Gerei a migration do banco com `dotnet ef migrations add`.
- Subi a aplicação inteira com Docker Compose e conferi os logs da API.
- Testei o fluxo no navegador com o meu token de staging: criar pedido, ver o QR Code do Pix e cancelar pedido.
- Publiquei no Render e testei em produção: criar Pix, aprovar, recusar, expirar e consultar o status no gateway (confirmado nos logs da API).
- Rodei os testes do front-end (`npm test`): 20 testes passando.
- Testei o layout e o fluxo de pedido no celular, na versão publicada.

## Licença

Distribuído sob a licença MIT. Veja [LICENSE](LICENSE).
