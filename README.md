# API de reservas para restaurantes

API REST para gerir restaurantes, mesas, clientes e reservas. Feita com C#, ASP.NET Core 10, Entity Framework Core e PostgreSQL.

**Estado:** fase 1 de 4. Ainda não tem autenticação, por isso não deve ser publicada como está.

## Correr

Precisas do [SDK do .NET 10](https://dotnet.microsoft.com/download) e do Docker.

```bash
docker compose up -d --wait
```

```bash
dotnet run --project src/Reservations.Api
```

As tabelas são criadas no primeiro arranque. Nessa altura aparece no log um `fail:` sobre `__EFMigrationsHistory`, que é normal: o EF Core procura a tabela de migrações antes de a criar.

Abre <http://localhost:5257/scalar> para ver e experimentar os endpoints.

## Testar

Com a base de dados do passo anterior ligada:

```bash
dotnet test
```

Os testes de integração criam uma base de dados temporária e apagam-na no fim. Para usar outro servidor, define `TEST_DATABASE` com a connection string.

## Endpoints

| Método | Caminho | O que faz |
|---|---|---|
| GET, POST | `/api/restaurants` | Listar e criar restaurantes |
| GET, PUT | `/api/restaurants/{id}` | Ver e alterar um restaurante |
| GET, POST | `/api/restaurants/{id}/tables` | Listar e adicionar mesas |
| GET | `/api/restaurants/{id}/availability?startsAt=&partySize=` | Mesas livres para um grupo |
| GET | `/api/restaurants/{id}/reservations?date=` | Reservas de um dia |
| POST | `/api/customers` | Criar cliente |
| GET | `/api/customers/{id}` | Ver cliente |
| POST | `/api/reservations` | Reservar |
| GET | `/api/reservations/{id}` | Ver reserva |
| POST | `/api/reservations/{id}/cancel` | Cancelar reserva |

Os erros seguem o formato Problem Details (RFC 9457):

| Código | Significado |
|---|---|
| 400 | Pedido mal formado |
| 404 | Não existe |
| 409 | Choca com algo que já existe, como uma mesa ocupada |
| 422 | Bem formado, mas quebra uma regra, como reservar fora do horário |

## Decisões

- **Datas em UTC, horários em hora local.** Uma reserva é um instante, mas "abre às 19:00" depende do fuso do restaurante e da hora de verão. A conversão está toda em `RestaurantClock`.
- **Fecho depois da meia-noite.** Se a hora de fecho for anterior à de abertura, o restaurante fecha no dia seguinte.
- **O fim da reserva é exclusivo.** Uma mesa reservada até às 21:30 pode ser reservada às 21:30.
- **Cancelar não apaga.** A reserva muda de estado e o histórico mantém-se.
- **Unicidade garantida pela base de dados.** Emails e números de mesa têm índices únicos, porque uma verificação só no código falha com pedidos simultâneos.
- **Sem camada de repositórios.** O `DbContext` já cumpre esse papel, e outra camada só acrescentaria código.
- **Testes com PostgreSQL real.** Uma base de dados em memória não aplica as mesmas regras e esconderia erros.

## Limitações conhecidas

- **Reservas duplicadas em simultâneo.** Dois pedidos no mesmo instante podem ambos ver a mesa livre e ambos reservar. Num teste manual com 20 pedidos simultâneos, 6 ficaram com a mesma mesa. É o objetivo da fase 3.
- **Sem autenticação.** Qualquer pessoa pode ler clientes e cancelar reservas. É o objetivo da fase 2.
- **Listas sem paginação.**

## Próximas fases

2. Login com JWT e permissões de cliente, funcionário e administrador
3. Impedir reservas duplicadas em simultâneo, com um teste que o prove
4. Integração contínua com GitHub Actions e imagem Docker da API
