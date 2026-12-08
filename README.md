# 💳 Análise de Faturas

Site pessoal para enviar a fatura do cartão, categorizar os gastos com IA e receber sugestões de economia.
Projeto de estudo de **C#** (backend e frontend com Blazor) e **HTML/CSS**.

## Como funciona

```
Navegador ──► GitHub Pages (Blazor WebAssembly: telas em C#, HTML e CSS)
                 │  login + upload do CSV (HTTPS, token JWT)
                 ▼
             Render grátis (API ASP.NET Core em C#)
                 │  só descrição + valor de cada compra
                 ▼
             Gemini (IA)  ── se falhar ou não houver chave, usa regras por palavra-chave
```

- **Senha e chave da IA ficam só na API** (variáveis de ambiente no Render), nunca no código nem no site.
- **Dados guardados no Neon** (Postgres gratuito): faturas, compras editadas, receitas, gastos fixos e suas regras.
  No seu PC, sem configurar nada, a API usa um arquivo SQLite local (`faturas-local.db`).

## Usuários

- **Admin**: o usuário de `Auth__Usuario` é criado como admin na primeira vez que a API sobe. Ele vê a aba
  Usuários e, no topo, o seletor **👤 Ver** para olhar os dados de qualquer usuário.
- **Usuário**: vê e altera só o que ele mesmo importou/lançou. A separação é feita no banco por
  *filtros globais* do Entity Framework (`BancoContexto.OnModelCreating`), então nenhum endpoint esquece de filtrar.
- Qualquer um troca a própria senha na tela de login (🔑 Alterar minha senha).
- Esqueceu a senha do admin? Gere um hash novo com `hash-senha`, coloque em `Auth__SenhaHash` e crie
  `Auth__RedefinirSenhaAdmin=true` no Render por um deploy (depois apague essa variável).

## Abas do site

| Aba | O que faz |
|---|---|
| 📊 Resumo | Receitas − faturas − gastos fixos = saldo, gráfico de rosca por categoria e dicas |
| 🧾 Compras | Editar nome e categoria de cada compra. Com "Lembrar para compras iguais", vale para as próximas faturas |
| 💰 Receitas | Salário, freelas etc. do mês |
| 🏠 Gastos fixos | Aluguel, luz, água... (botão para copiar do mês anterior) |
| ⬆️ Importar | Um ou vários CSVs de uma vez; tudo soma no mês escolhido no topo |
| 👥 Usuários (só admin) | Criar usuários, redefinir senha, apagar e "Ver dados" de qualquer um |
| 💬 Chat com IA | Perguntas sobre o mês; a IA sugere mudanças e você clica em "Aplicar" |
- **Privacidade**: antes de ir para a IA, a descrição passa pelo `Anonimizador` (remove números longos e e-mails).
  No plano gratuito do Gemini o Google pode usar o conteúdo enviado para melhorar seus produtos.

## Estrutura

| Pasta | O que é | O que você aprende |
|---|---|---|
| `src/Faturas.Shared` | `record`s compartilhados entre site e API | tipos, records, projetos referenciados |
| `src/Faturas.Api` | API (Minimal APIs, JWT, CORS, rate limit, HttpClient, Entity Framework Core) | ASP.NET Core, injeção de dependência, interfaces, banco de dados |
| `src/Faturas.Web` | Site Blazor WebAssembly | componentes `.razor`, formulários, chamadas HTTP |
| `src/Faturas.Web/wwwroot/css/app.css` | Todo o visual, escrito à mão | CSS: variáveis, flexbox, grid, responsivo |
| `tests/Faturas.Api.Tests` | Testes xUnit (unidade e ponta a ponta) | testes automatizados |

## Rodar no seu computador

Pré-requisito: [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
# 1) Gere o hash da sua senha (a senha em si nunca é salva)
dotnet run --project src/Faturas.Api -- hash-senha "SuaSenhaForte"

# 2) Guarde as configurações locais como "user secrets" (ficam fora do repositório)
cd src/Faturas.Api
dotnet user-secrets set "Auth:Usuario" "gabriel"
dotnet user-secrets set "Auth:SenhaHash" "<cole o hash do passo 1>"
dotnet user-secrets set "Auth:JwtChave" "<qualquer texto aleatório com 32+ caracteres>"
dotnet user-secrets set "Gemini:ChaveApi" "<opcional: sua chave do Google AI Studio>"
cd ../..

# 3) Em um terminal, a API (http://localhost:5100)
dotnet run --project src/Faturas.Api

# 4) Em outro terminal, o site (http://localhost:5173)
dotnet watch --project src/Faturas.Web

# Testes
dotnet test
```

Para testar, use o arquivo [`exemplos/fatura-exemplo.csv`](exemplos/fatura-exemplo.csv).

## Publicar (grátis)

### 1. API no Render
1. Crie uma conta em [render.com](https://render.com) entrando com o GitHub.
2. **New → Blueprint** e escolha este repositório. O Render lê o `render.yaml`.
3. Preencha as variáveis pedidas:
   - `Auth__Usuario`: seu usuário
   - `Auth__SenhaHash`: o hash gerado com `hash-senha`
   - `Gemini__ChaveApi`: chave criada em [aistudio.google.com](https://aistudio.google.com/apikey) (opcional)
   - `ConnectionStrings__Banco`: connection string do [Neon](https://neon.com) (botão **Connect**, formato `postgresql://...`).
     As tabelas são criadas sozinhas na primeira vez que a API sobe.
   - `Auth__JwtChave` é gerada automaticamente.
4. Anote o endereço da API (ex.: `https://analise-faturas-api.onrender.com`). Se for diferente, ajuste
   `src/Faturas.Web/wwwroot/appsettings.Production.json`.

> O plano grátis "dorme" após 15 min sem uso. O site já cutuca a API ao abrir a tela de login, mas a primeira
> requisição do dia pode levar até ~1 minuto.

### 2. Site no GitHub Pages
1. No repositório: **Settings → Pages → Source: GitHub Actions**.
2. Todo push na `main` que mexer no site roda o workflow `pages.yml` e publica em
   `https://gabriel-saraivam.github.io/analise-faturas/`.
3. A API só aceita chamadas vindas desse endereço (`OrigensPermitidas` em `appsettings.json`).

## Formato do CSV

Colunas na ordem **data, descrição, valor**, separadas por `;` ou `,`, com ou sem cabeçalho:

```
Data;Descrição;Valor
05/11/2026;IFOOD *RESTAURANTE;45,90
2026-11-06,Uber Trip,23.45
```

Valores negativos (pagamentos e estornos) aparecem na lista, mas não entram nos totais.

## Ideias para os próximos passos

- [ ] Ler PDF da fatura, além de CSV
- [ ] Gráfico de linha com a evolução dos gastos mês a mês
- [ ] Trocar `EnsureCreated` por migrations do EF Core (para evoluir as tabelas sem perder dados)
- [ ] Modo escuro no CSS (dica: `@media (prefers-color-scheme: dark)` + variáveis)
- [ ] Permitir corrigir a categoria de uma compra na tabela
