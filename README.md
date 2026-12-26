# API de reservas para restaurantes

API REST para reservar mesas, com um painel para os funcionários. Feita com C#, ASP.NET Core 10, Entity Framework Core, PostgreSQL e TypeScript.

> **In English:** a restaurant reservations API with role-based access, a background email queue and a small staff panel. Its main guarantee is that two people can never book the same table for the same time, even with simultaneous requests. Code, comments and tests are in English. The [live demo](https://reservas-api-t293.onrender.com) may take a minute to wake up.

**[Abrir a demo](https://reservas-api-t293.onrender.com)** e carregar em "Entrar como funcionário". O alojamento é gratuito: se estiver a dormir, demora cerca de um minuto a abrir. A documentação da API está em [/scalar](https://reservas-api-t293.onrender.com/scalar).

![Painel com as reservas de um dia e o formulário de nova reserva](docs/painel.png)

## Experimentar no teu computador

Só precisas do Docker:

```bash
docker compose up --build --wait
```

| Endereço | O que é |
|---|---|
| <http://localhost:8080> | Painel dos funcionários |
| <http://localhost:8080/scalar> | Documentação interativa da API |
| <http://localhost:8025> | Emails enviados, que não chegam a sair do teu computador |

Contas de demonstração, todas com a palavra-passe `demo-password`:

| Email | Permissões |
|---|---|
| `staff@demo.example` | Gere as reservas do seu restaurante |
| `ana@demo.example` | Cliente: gere as suas próprias reservas, só pela API |
| `admin@demo.example` | Cria restaurantes, mesas e funcionários |

### Partilhar por um link temporário

Cria um ficheiro `.env` na raiz do projeto, com valores teus. O Git ignora-o.

```
JWT_KEY=um-texto-aleatorio-com-pelo-menos-32-caracteres
ADMIN_PASSWORD=outra-palavra-passe-so-tua
```

```bash
docker compose -f compose.yaml -f compose.tunnel.yaml up --build -d
```

O endereço, terminado em `trycloudflare.com`, aparece aqui passados alguns segundos:

```bash
docker compose -f compose.yaml -f compose.tunnel.yaml logs tunnel
```

As contas `staff@demo.example` e `ana@demo.example` mantêm a palavra-passe pública. O link funciona enquanto o computador estiver ligado e muda de cada vez que o túnel arranca. Para o desligar e apagar os dados:

```bash
docker compose -f compose.yaml -f compose.tunnel.yaml down -v
```

## O problema principal: reservas em simultâneo

Verificar se a mesa está livre e só depois gravar parece correto, mas dois pedidos podem verificar ao mesmo tempo e gravar os dois. Na primeira versão, 20 pedidos simultâneos deram **6 reservas para a mesma mesa**.

A solução tem duas partes:

1. **Uma restrição de exclusão no PostgreSQL** torna impossível gravar duas reservas sobrepostas, seja qual for o código que as grava.
2. **Um bloqueio na linha da mesa** (`FOR NO KEY UPDATE`) põe em fila os pedidos para essa mesa. Pedidos para mesas diferentes não esperam uns pelos outros.

A restrição bastaria para garantir os dados, mas inserções simultâneas podem bloquear-se mutuamente. Medi com o `pgbench`: 24 ligações a disputar a mesma mesa durante 20 segundos.

| | Deadlocks | Transações concluídas |
|---|---|---|
| Só a restrição | 42 | 64 |
| Restrição e bloqueio | 0 | 45 792 |

É um caso extremo, feito para expor o problema. Os testes estão em [`ConcurrencyTests.cs`](tests/Reservations.Tests/ConcurrencyTests.cs) e a implementação em [`ReservationService.cs`](src/Reservations.Api/Services/ReservationService.cs).

## Desenvolver

Precisas do [SDK do .NET 10](https://dotnet.microsoft.com/download), do Node 22 e do Docker.

```bash
docker compose up -d --wait db mail
```

```bash
dotnet run --project src/Reservations.Api
```

A API fica em <http://localhost:5257>. No primeiro arranque aparece no log um `fail:` sobre `__EFMigrationsHistory`, que é normal: o EF Core procura a tabela de migrações antes de a criar.

Para trabalhar no painel, noutro terminal:

```bash
cd web && npm install && npm run dev
```

### Testes

```bash
dotnet test
```

```bash
cd web && npm test
```

Os testes da API usam um PostgreSQL real: cada classe cria uma base de dados temporária e apaga-a no fim. Para usar outro servidor, define `TEST_DATABASE` com a connection string.

### Estrutura

| Pasta | Conteúdo |
|---|---|
| `src/Reservations.Api/Controllers` | Rotas e permissões por função |
| `src/Reservations.Api/Services` | Regras de negócio |
| `src/Reservations.Api/Domain` | Entidades e cálculo de horários |
| `src/Reservations.Api/Auth` | Tokens e utilizador atual |
| `src/Reservations.Api/Emails` | Fila e envio de emails |
| `src/Reservations.Api/Data` | Base de dados e migrações |
| `web` | Painel em TypeScript, sem framework |

## Endpoints

| Método | Caminho | Quem pode | O que faz |
|---|---|---|---|
| POST | `/api/auth/register` | Todos | Criar conta de cliente |
| POST | `/api/auth/login` | Todos | Entrar |
| GET | `/api/restaurants` | Todos | Listar restaurantes |
| GET | `/api/restaurants/{id}` | Todos | Ver um restaurante |
| POST, PUT | `/api/restaurants`, `/api/restaurants/{id}` | Admin | Criar e alterar restaurantes |
| GET | `/api/restaurants/{id}/tables` | Todos | Listar mesas |
| POST | `/api/restaurants/{id}/tables` | Admin | Adicionar mesa |
| POST | `/api/restaurants/{id}/staff` | Admin | Criar conta de funcionário |
| GET | `/api/restaurants/{id}/availability` | Todos | Mesas livres para um grupo |
| GET | `/api/restaurants/{id}/reservations` | Funcionário, admin | Reservas de um dia |
| POST | `/api/reservations` | Com login | Reservar |
| GET | `/api/reservations/mine` | Cliente | As minhas reservas |
| GET | `/api/reservations/{id}` | Com login | Ver reserva |
| POST | `/api/reservations/{id}/cancel` | Com login | Cancelar reserva |
| GET, POST | `/api/customers` | Funcionário, admin | Procurar por email e criar cliente |
| GET | `/api/customers/{id}` | Funcionário, admin | Ver cliente |
| GET | `/health` | Todos | Estado da API e da base de dados |

Os erros seguem o formato Problem Details (RFC 9457):

| Código | Significado |
|---|---|
| 400 | Pedido mal formado |
| 401 | Falta o login, ou expirou |
| 403 | Sem permissão |
| 404 | Não existe, ou pertence a outra pessoa |
| 409 | Choca com algo que já existe, como uma mesa ocupada |
| 422 | Bem formado, mas quebra uma regra, como reservar fora do horário |
| 429 | Demasiadas tentativas de login |

## Decisões

- **Datas em UTC, horários em hora local.** Uma reserva é um instante, mas "abre às 19:00" depende do fuso do restaurante e da hora de verão. A conversão está em `RestaurantClock`.
- **Endpoints privados por defeito.** Os públicos dizem-no explicitamente, por isso um esquecimento fecha a porta em vez de a abrir.
- **404 para reservas de outras pessoas.** Um 403 confirmaria que a reserva existe.
- **Emails gravados com a reserva.** Ficam numa fila na mesma transação e são enviados em segundo plano. Se o servidor de email falhar, a reserva mantém-se e o envio repete-se até 5 vezes. Em casos raros um email pode chegar duas vezes, o que é melhor do que não chegar.
- **Cancelar não apaga.** A reserva muda de estado e o histórico mantém-se.
- **Sem camada de repositórios.** O `DbContext` já cumpre esse papel, e outra camada só acrescentaria código.
- **Sem microserviços.** Uma aplicação e uma base de dados chegam para este problema e permitem transações simples.

## Limitações conhecidas

- **Os emails de registo não são confirmados.** Por isso, quem já foi registado por um funcionário não consegue criar conta com o mesmo email: ligar as duas coisas sem confirmação daria acesso a dados de outra pessoa.
- **O token dura 60 minutos e não pode ser revogado antes disso.** Para produção faltariam tokens de renovação.
- **O limite de tentativas de login é por endereço IP e por instância.** Com várias instâncias, cada uma faz a sua contagem.

## Publicar

O `compose.yaml` é só para uso local, porque os segredos dele são públicos.

### Demo gratuita no Render e no Neon

1. No [Neon](https://neon.com), cria um projeto com PostgreSQL 16 em Frankfurt. Em **Connect**, desliga **Connection pooling** e copia o endereço que começa por `postgresql://`. As migrações precisam de uma ligação direta.
2. Abre [este repositório no Render](https://render.com/deploy?repo=https://github.com/rafaelgomesdevv/reservas-api) e cola o endereço em `ConnectionStrings__Database`. O resto vem do [`render.yaml`](render.yaml).

No plano gratuito a aplicação adormece sem visitas e demora cerca de um minuto a acordar. Também não consegue enviar emails por SMTP: ficam na fila.

### Noutro servidor

Usa a imagem do `Dockerfile`, que responde na porta 8080, atrás de um proxy com HTTPS e define:

| Variável | Valor |
|---|---|
| `ConnectionStrings__Database` | Ligação ao PostgreSQL, em formato Npgsql ou como URL `postgresql://` |
| `Jwt__Key` | Segredo aleatório com pelo menos 32 caracteres |
| `Admin__Email`, `Admin__Password` | Primeira conta de administrador |
| `ClientAddressHeader` | Cabeçalho onde o proxy põe o endereço do visitante, como `CF-Connecting-IP` na Cloudflare. Sem ele, todos contam como um só no limite de tentativas. Usa apenas um que o proxy substitua sempre, ou qualquer pessoa o pode falsificar |
| `Smtp__Host`, `Smtp__Port`, `Smtp__Username`, `Smtp__Password`, `Smtp__From` | Servidor de email. Sem `Smtp__Host`, os emails ficam na fila |

As migrações são aplicadas no arranque.
