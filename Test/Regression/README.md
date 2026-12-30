# SOLID — suíte de regressão

Referência: Enunciado IS 2026/2027, §§ 2.1–2.4, 4, 5 e 7. Implementação analisada: `GabrielAsafe/projeto_IS`, `master`, commit `e5482622f71a7c9f5609dbe3911301caddf66344`.

## Instalação

Extrair este ZIP **na raiz do clone** (a pasta que contém `SOLID.slnx`), integrando `Test/Regression/` sem substituir a coleção `Test/Bruno.yaml`. Não há alteração ao código C# de produção. Requer Python 3.10+; para validação XSD e MQTT instalar opcionalmente:

```bash
python -m pip install lxml 'paho-mqtt>=2,<3'
```

No Windows usar `py -3` se `python` não estiver disponível. Os testes principais usam apenas a biblioteca padrão; lxml é necessário para comprovar validação XSD e paho-mqtt para o broker MQTT. Os testes de integração precisam do SDK .NET 10 e das dependências NuGet do projeto instaladas.

## 1. Validação offline (não altera a base de dados)

Na raiz do repositório, executar:

```bash
python Test/Regression/regression.py --offline --json Test/Regression/resultados-offline-novo.json
```

O script abre `Data/database.db` em modo somente leitura e executa `schema.sql` + `seed.sql` numa BD SQLite em memória. Verifica integridade, dados obrigatórios, correspondência com os scripts, cascatas, timestamps, valores de humidade e XSD. `resultados-offline.json` contém a execução original feita durante a revisão (6 casos PASS, 2 FAIL; as duas falhas têm quatro subtestes cada).

## 2. Preparar uma BD de teste descartável

**Não arrancar o middleware contra a BD de entrega para estes testes.** Os testes criam e eliminam recursos com nomes `reg-...` (e nomes automáticos atribuídos pelo servidor nos casos de duplicação/omissão) e limpam as applications criadas, mas podem ficar resíduos se ocorrer uma interrupção. Uma BD descartável é a proteção principal; não a eliminar enquanto o middleware estiver a correr. Não correr suites em paralelo nem usar a aplicação de produção.

PowerShell, a partir da raiz:

```powershell
$testDb = Join-Path (Get-Location) ("Data\regression-" + [guid]::NewGuid().ToString() + ".db")
$env:ConnectionStrings__DefaultConnection = "Data Source=$testDb"
dotnet run --project middleware/middleware.csproj --no-launch-profile -- --urls http://localhost:8765
```

Bash (Linux/macOS):

```bash
TEST_DB="$PWD/Data/regression-$(date +%s)-$$.db"
ConnectionStrings__DefaultConnection="Data Source=$TEST_DB" \
  dotnet run --project middleware/middleware.csproj --no-launch-profile -- --urls http://localhost:8765
```

A aplicação cria o esquema. Não é necessário aplicar seed para os testes de API, que criam fixtures próprias. A configuração absoluta contorna o caminho relativo com barras invertidas de `appsettings.json`. Com o serviço a correr, num segundo terminal:

```bash
python Test/Regression/regression.py --api --json Test/Regression/resultados-api.json
```

O teste de HTTP arranca um recetor de POST efémero em `127.0.0.1`. Middleware e runner devem estar na mesma máquina; se separados, definir `--callback-bind 0.0.0.0 --callback-host <IP-alcançável-pelo-middleware>` e limitar acesso à rede de testes. Não usar em serviços públicos. A expiração é verificada com espera limitada (18 s por defeito, ajustável por `--expiry-timeout`). A espera é exclusivamente uma técnica do teste, não uma implementação de polling da válvula.

## 3. MQTT

Arrancar um broker de teste local em `localhost:1883` (ex.: Mosquitto configurado para aceitar conexões locais). Instalar `paho-mqtt` e executar:

```bash
python Test/Regression/regression.py --api --mqtt mqtt://localhost:1883 --json Test/Regression/resultados-mqtt.json
```

Ou só o caso MQTT:

```bash
python Test/Regression/regression.py --mqtt mqtt://localhost:1883 --pattern N03
```

Subscrição MQTT usa `api/solid/<app>/<channel>`, sem barra inicial; a propriedade `endpoint` contém o endereço do broker. O teste confirma os dois eventos, o caminho, o recurso JSON e o tópico. Utiliza broker local sem autenticação/TLS; autenticação ou broker externo não faz parte deste perfil.

## 4. Válvula e XML

Parar o MoistureSensor para resultados determinísticos. Usar uma instância de teste dedicada da WaterValve. Mover, se necessário, o XML histórico para outro local antes do arranque (a suíte não o elimina). Arrancar a válvula num terceiro terminal:

```bash
dotnet run --project Simulation/WaterValve/WaterValve.csproj --no-launch-profile -- --urls http://localhost:5238
```

Na raiz do repositório:

```bash
python Test/Regression/regression.py --api --valve http://localhost:5238 --xml Simulation/WaterValve/bin/Debug/net10.0/notifications.xml --json Test/Regression/resultados-valve.json
```

O caso VAL01 publica 0, limiar-1, limiar, 100 e limiar-1 via **middleware** e confirma `/status`. VAL02 publica e elimina um registo no middleware, valida o XML inteiro por XSD e verifica os dois eventos de notificação persistidos. VAL04 verifica rejeição de pedido sem recurso. O caminho XML pode variar com o diretório de build. A WaterValve escreve no seu XML real: usar a instância descartável indicada.

**Configuração de limiar:** o código atual define 40 diretamente em `Program.cs`. Após implementar configuração (por exemplo `Valve__Threshold=55`), iniciar uma instância com limiar 55 e executar:

```bash
python Test/Regression/regression.py --valve http://localhost:5238 --expected-threshold 55 --pattern VAL03
python Test/Regression/regression.py --valve http://localhost:5238 --pattern VAL01
```

`VAL03` mede o resultado da configuração, não inventa um endpoint ainda inexistente. O valor deve estar entre 1 e 99 para o teste de fronteira. O perfil `--valve` não pode ser combinado com `--sensor`, para evitar que medições aleatórias interfiram nos estados esperados.

## 5. Sensor real

Com BD descartável, middleware e válvula em execução, arrancar:

```bash
dotnet run --project Simulation/MoistureSensor/MoistureSensor.csproj
```

Num terminal adicional, executar:

```bash
python Test/Regression/regression.py --sensor --pattern SENSOR01 --json Test/Regression/resultados-sensor.json
```

O teste observa pelo menos 4 novas medições em até 10 s, todas entre 0 e 100, e verifica a cadência pelos timestamps (tolerância de 0,5 a 2 s, resolução de 1 s e algum jitter). A observação consulta o middleware apenas para recolher evidência de teste; a WaterValve deve continuar exclusivamente orientada por eventos. Não elimina os dados gerados pelo sensor; eliminar a BD de teste depois de parar os processos.

## 6. Matriz de casos (34 casos principais)

| IDs | Requisito | Perfil |
|---|---|---|
| DB01–DB07, XSD01 | BD, scripts, seed, integridade, exemplo histórico, XSD | offline (8) |
| A01–A02 | Application CRUD e nomes | API |
| C01–C02 | Channel CRUD e nomes/escopo | API |
| D01–D02 | Data-record CRD, formatos XML/JSON/texto, imutabilidade | API |
| S01–S03 | Subscription CRD, `/subs`, nomes, evt=1/2 | API |
| DISC01 | Discovery recursiva, todos os tipos e escopos; folhas vazias | API |
| ERR01–ERR04 | Nomes, res-type, pais inexistentes, endpoint e expiração inválidos | API |
| CASCADE01 | Eliminação hierárquica | API |
| EXP01–EXP02 | Expiração automática, ausência de prazo, timezone ISO 8601 | API |
| N01–N02 | HTTP creation/deletion, isolamento, expiração | API |
| N03 | MQTT: ambos os eventos, tópico e payload | MQTT |
| DOC01 | OpenAPI: verbos, rotas e header discovery documentado | API |
| VAL01–VAL04 | Rega, XML/XSD, limiar configurado, rejeição de payload inválido | Valve |
| SENSOR01 | Cadência e intervalo de humidade | Sensor |

**Convenções de teste:** códigos usados pelo projeto (201/200/204/404; GET genérico e PUT em recursos imutáveis devem ser rejeitados). Para entrada inválida adota-se HTTP 400, em vez de aceitar dados semanticamente inválidos; o enunciado não enumera todos os códigos de erro. `ERR03`, `ERR04` e `EXP02` devem evidenciar falhas reais de validação/semântica, não ser removidos para obter verde. `DOC01` exige explicitar o header no OpenAPI; apenas comentar a operação não basta. A comparação SQL ignora IDs e timestamps gerados; compara paths e valores de negócio. Os testes de API remota não verificam a caracterização completa do desempenho, nem substituem a revisão de concorrência, segurança ou da documentação.

## 7. Execução parcial e resultados

```bash
python Test/Regression/regression.py --api --pattern DISC01
python Test/Regression/regression.py --offline --pattern DB02
python Test/Regression/regression.py --help
```

Cada execução devolve código 0 se não houver falhas/erros, 1 caso contrário. `--json` guarda os resultados individuais e contagens por caso; subtestes negativos podem elevar a contagem de eventos de falha do unittest. `SKIP` significa perfil não selecionado ou, no XSD offline, ausência de lxml; nunca conta como aprovado. Um erro de pré-arranque pode ser reportado como `setUpClass` e significa ambiente não disponível, não teste funcional concluído.

## 8. Verificações manuais adicionais

- **Persistência após reinício:** iniciar uma BD de teste, criar application/channel/data-record/subscription com cURL privado (ver `curl-crud.sh`), parar/reiniciar middleware com o *mesmo* ficheiro e confirmar GET; limpar no fim. Não está automatizado porque o runner não controla o serviço externo.
- **XSD e mensagens inválidas:** confirmar que a aplicação trata o caso de schema em falta como erro, que uma notificação inválida não muda a válvula e que a área de quarentena (se implementada) não contamina o XML válido. O XSD atual aceita strings arbitrárias, pelo que a validação de estrutura não prova toda a semântica.
- **Escopo de nomes:** discutir com o docente a interpretação de unicidade entre data-record e subscription sob o mesmo channel; o projeto aplica índices separados. Validar também caracteres reservados em URI e criação concorrente de nomes iguais.
- **Entrega:** executar `dotnet build SOLID.slnx` no ambiente .NET 10; confirmar ZIP com `identification.txt`, `Project/`, `Report/`, `Other/`, `Data/`, relatório final e apêndice de contributos reais.
- **Bruno:** a coleção existente usa nomes fixos (`test-app`, `app-1` etc.) e não contém asserções de teste. A suíte complementar usa nomes únicos, checks explícitos, limpeza e relatório JSON.

## 9. Apêndice de cURL

`curl-crud.sh` contém comandos para todos os recursos, discovery e limpeza, para adaptar ao Apêndice A do modelo. Requer Bash e curl. Utilizar somente contra a BD de teste. Se correr uma segunda vez, gera um nome de application diferente.
