# Eletrônica New Star — Versão Desktop (C# + SQLite)

Versão para Windows do sistema de gestão da assistência técnica, derivada do sistema web da pasta-mãe (`backend/` + `frontend/`).
Mesmas regras de negócio, mas **um único programa** (sem servidor, sem Node, sem PostgreSQL): os dados ficam num arquivo SQLite local.

## Stack

| Camada | Tecnologia |
| --- | --- |
| Interface | WPF (.NET 8, Windows 10/11) — tema na mesma paleta do sistema web |
| Regras de negócio | `NewStar.Core` (biblioteca C# sem dependência de interface) |
| Banco | SQLite (`Microsoft.Data.Sqlite` + Dapper, SQL manual com transações, como no original) |
| Senhas | BCrypt |
| PDFs | QuestPDF (OS/orçamento em A4; comprovante de entrada, nota de pagamento e fechamento de caixa em bobina 80 mm) |
| Testes | xUnit (regras e PDFs) + teste de fumaça da interface com capturas de tela |

## Estrutura

```
eletronica-desktop/
├─ src/NewStar.Core/        Banco (Schema.cs, Database.cs), modelos, serviços e PDFs
├─ src/NewStar.Desktop/     Telas WPF (Views/), tema (Infra/Theme.xaml), formulários e diálogos (Infra/)
├─ tests/NewStar.Tests/     Testes das regras de negócio e dos PDFs
├─ tests/NewStar.UiSmoke/   Abre todas as telas/diálogos com dados de exemplo e grava PNGs
└─ publicar.ps1             Gera o programa para instalar na loja
```

## Como usar (desenvolvimento)

Pré-requisito: SDK do .NET 8 ou superior.

```powershell
dotnet build
dotnet test tests/NewStar.Tests                       # 20 testes de regras + PDFs
dotnet run --project src/NewStar.Desktop              # abre o sistema
dotnet run --project tests/NewStar.UiSmoke -v q -- C:\pasta\capturas   # opcional: capturas das telas
```

> O teste de fumaça usa um banco temporário próprio; mas, por detalhe do WPF, também abre (e cria vazio) o banco real em `%LOCALAPPDATA%\EletronicaNewStar`.

## Instalar na loja

```powershell
.\publicar.ps1          # gera .\publicado\EletronicaNewStar.exe (~80 MB, autônomo: não precisa instalar o .NET)
.\publicar.ps1 -Leve    # menor, mas exige o ".NET 8 Desktop Runtime" no computador
```

Copie o `.exe` para o computador da loja e dê dois cliques. Não há instalador.

## Primeiro acesso

Login: `admin@eletronicanewstar.com.br` / senha `admin123`. **O sistema obriga a criar uma senha pessoal no primeiro acesso.**
Depois, cadastre os demais usuários em *Usuários & Acessos* (todo usuário novo também precisa trocar a senha ao entrar).
Diferente do sistema web, **não há usuários de demonstração** nem senha `123456`.

Perfis (iguais ao web):

| Perfil | Acessa |
| --- | --- |
| Administrador | tudo (dashboard, financeiro, técnicos, usuários, empresa e backup, exclusões) |
| Atendente | OS, caixa, clientes, equipamentos, estoque |
| Técnico | OS (vem filtrado nas dele), equipamentos, estoque (movimentação) |

## Onde ficam os dados

`%LOCALAPPDATA%\EletronicaNewStar\`

- `eletronica.db` — banco SQLite
- `fotos\` — fotos de entrada/saída dos equipamentos
- `backups\` — o programa faz **1 cópia por dia** ao abrir (guarda as 14 últimas)
- `erros.log` — detalhe de erros inesperados

Em *Empresa e Backup* (administrador): editar os dados que saem nos PDFs, fazer backup para pen drive/nuvem e restaurar um backup (guarda uma cópia dos dados atuais antes de substituir).
O backup manual e o da **pasta externa** são `.zip` completos (banco + fotos). Configure a pasta externa (pen drive, HD externo ou OneDrive) em *Empresa e Backup*: o sistema grava 1 cópia por dia ao abrir e guarda as últimas 30. A restauração aceita `.zip` (banco + fotos) e `.db` antigos.
**Importante:** o backup diário automático em `backups\` fica na mesma máquina; use a pasta externa.

## Licenças

PDFs com QuestPDF na licença *Community* (gratuita para empresas com faturamento anual abaixo de US$ 1 milhão; confirme em questpdf.com/license). Se a empresa ultrapassar esse limite, adquira a licença ou migre para outra biblioteca.

## Equivalência com o sistema web

| Web | Desktop |
| --- | --- |
| Dashboard, OS, Caixa, Clientes, Equipamentos, Estoque, Técnicos, Financeiro & Garantia, Usuários | mesmas telas e permissões |
| Status da OS, histórico, estorno de peças ao cancelar, recálculo de total (mão de obra + peças − desconto) | idêntico (`ServiceOrderService`) |
| Caixa: abertura, sangria/suprimento, fechamento com conferência, entrega com recebimento (parcial/à vista/parcelado com juro da maquininha), devolução sem conserto | idêntico (`CashSessionService`, `CashierService`, `PaymentRules`) |
| Receber só com caixa aberto; conta a receber gerada na entrega | idêntico |
| Garantia automática por dias, chamados de garantia | idêntico |
| Código de barras (leitor USB digita no campo de busca; Enter abre a peça) | idêntico |
| ViaCEP no cadastro de cliente | botão "Buscar CEP" (precisa de internet; sem ela, preenche à mão) |
| PDFs via PDFKit | PDFs via QuestPDF, abertos no leitor padrão do Windows (imprima de lá) |

### O que mudou de propósito

- **Sem API/Swagger/JWT/CORS/upload via HTTP**: não existe mais rede, então boa parte das pendências de segurança da versão web deixa de existir (token na URL, `/uploads` sem login, `/api-docs`, CORS, HTTPS). O que continua valendo: o banco local não é criptografado (quem tem acesso ao Windows tem acesso aos dados) — use conta de Windows com senha.
- **Entrega e recebimento numa transação só**: se algo falha (ex.: caixa fechado), nada é gravado pela metade. No web eram etapas separadas.
- **Sem `Transferência`** como forma de pagamento (já não era aceita pelo validador do web).
- Datas em horário local; dinheiro arredondado em 2 casas.
- Uma OS **entregue** não muda mais de status; uma **cancelada** pode ser reaberta.

### Não portado (ainda)

- Importação dos dados do PostgreSQL atual (não foi pedido). Se quiser levar os dados da versão web, dá para escrever um importador a partir de `pg_dump`/CSV — as tabelas têm os mesmos nomes e colunas.
- Instalador (MSI/MSIX) e atualização automática.
- Impressão direta em impressora térmica (hoje: PDF aberto no leitor).
