# Produção SIG

## Visao geral

Planejamento e controle de produtos, checklists, kits e ordens de servico.

- Checklists, etiquetas e relatorios de producao.
- Ordens de servico, desbaiamento e requisicoes de materiais.
- Kits de solucao, manutencao e desmontagem.
- Produtos, estoque e central de modelos.

## Ambiente de desenvolvimento

- Windows e SDK .NET 10.
- Pacotes e licenca Telerik UI for WPF configurados localmente.
- PostgreSQL com os objetos e permissoes exigidos pelo modulo.
- PowerShell 7 e Inno Setup 6 para gerar instaladores.

Mantenha este repositorio, `BibliotecasSIG` e `Update` como pastas irmas. Os arquivos de projeto usam referencias relativas entre esses repositorios.

O projeto principal e `Producao/Producao.csproj`. Abra `Producao.sln` ou execute na raiz do repositorio:

```powershell
dotnet restore Producao.sln
dotnet build Producao.sln -c Release
```

As versoes exatas das dependencias estao no arquivo de projeto. Configure o feed Telerik sem versionar senhas ou tokens.

## Configuracao e cuidados

Confira `Producao/App.config` e a classe de configuracao de banco do modulo. Defina host, banco do exercicio e credenciais adequadas ao ambiente. A compilacao nao cria tabelas nem concede permissoes PostgreSQL.

Nao inclua senhas, tokens, arquivos pessoais ou exportacoes reais em commits. Valide consultas e gravacoes em homologacao com uma conta autorizada antes de distribuir.

## Testes e homologacao

Ha verificacoes em `Tests/EtiquetasKit/EtiquetasKit.csproj`:

```powershell
dotnet run --project Tests/EtiquetasKit/EtiquetasKit.csproj -c Release
```

Leia o teste e suas dependencias antes de executar. Confira abertura das telas, filtros, consultas e fluxos modificados. Integracoes, impressoes e gravacoes precisam de validacao especifica; um build aprovado nao garante acesso ao banco ou aos servicos externos.

## Distribuicao

`deploy.ps1`, `Setup.iss` e `scripts/` implementam a publicacao. O servidor padrao e `https://atualizasig.cipolatti.com.br`.

Mantenha `Version`, `AssemblyVersion` e `FileVersion` iguais no projeto. Para gerar os artefatos sem enviar ao servidor:

```powershell
./deploy.ps1 -Changelog @("Descricao das alteracoes") -SkipServerUpload
```

Para enviar, execute sem `-SkipServerUpload` usando credenciais autorizadas. A publicacao gera um rascunho para homologacao; a liberacao ocorre na Central. Consulte os parametros do script para caminho do Inno Setup e envio de artefatos existentes.

Push Git envia codigo/documentacao; nao equivale a publicar uma versao do aplicativo. Nao versione `bin/`, `obj/`, pacotes ou instaladores gerados.


## Publicação de versões

Consulte o [tutorial de atualizações](docs/TUTORIAL_ATUALIZACOES.md) para gerar os pacotes, enviar um rascunho à Central SIG, homologar e liberar em produção.

No PowerShell 7, após atualizar `Version`, `AssemblyVersion` e `FileVersion` em `Producao/Producao.csproj`:

```powershell
.\deploy.ps1 -Changelog @('Descreva as alterações desta versão')
```

Para apenas gerar os arquivos, acrescente `-SkipServerUpload`. O envio cria um rascunho; a liberação é feita no painel da Central.
