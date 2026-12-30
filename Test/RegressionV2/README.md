# SOLID • revisão da execução de 30/12/2026

Extrair o ZIP na raiz do clone. A suite fica em Test/RegressionV2 e a amostra em Amostra/Data. Ambas podem coexistir com a versão anterior e com Data/database.db. Não foram alterados os ficheiros C#.

## Resultados do terminal enviado

| Perfil | Passou | Falhou | Erro | Ignorado |
|---|---:|---:|---:|---:|
| Offline | 6 | 2 | 0 | 0 |
| API | 13 | 5 | 2 | 6 |

DB02 e DB04 geraram quatro falhas cada. O último comando repetiu DB02. A API registou cinco falhas de DOC01, quatro de ERR02, três de ERR03, duas de ERR04 e uma de EXP02. O texto intercalado na linha de EXP01 não conta como outra execução. MQTT, válvula e sensor ficaram ignorados.

## Repetir os casos HTTP

O recetor anterior assumia Content-Length e podia devolver 400 a pedidos com Transfer-Encoding chunked. O log apenas confirma que a fila ficou vazia. A nova versão aceita ambos, assinala JSON inválido e distingue rejeição de ausência de POST. Foram testados localmente os três casos de transporte, sem a API .NET.

Na raiz, com Python 3.10+ e o middleware numa BD descartável, executar cada comando separadamente e esperar pelo fim.

```bash
python Test/RegressionV2/test_callback.py -v
python Test/RegressionV2/regression.py --api --pattern N01
python Test/RegressionV2/regression.py --api --pattern N02
python Test/RegressionV2/regression.py --api --json resultados-api-v2.json
```

O recetor é automático. Se não chegar POST, verificar a saída do middleware para Notification failed ou Failed to notify. Se estiver num contentor, configurar --callback-host com o endereço do anfitrião acessível ao serviço e --callback-bind com a interface de teste adequada. O valor por omissão é 127.0.0.1. Os testes escrevem e limpam recursos próprios. Para arrancar o middleware em Linux com uma BD nova, usar outro terminal na raiz.

```bash
TEST_DB="$(mktemp "$PWD/Data/regression-XXXXXXXX.db")"
ConnectionStrings__DefaultConnection="Data Source=$TEST_DB" dotnet run --project middleware/middleware.csproj --no-launch-profile -- --urls http://localhost:8765
```

## Verificar a amostra em separado

```bash
python Test/RegressionV2/regression.py --offline --repo Amostra
python Test/RegressionV2/regression.py --offline
```

O primeiro comando verifica a amostra mínima recriada a partir do SQL do commit e548262 e uma cópia do XSD. Resultado com lxml instalado foi 7 aprovados e DB07 ignorado por falta de histórico do sensor. O segundo verifica a BD do clone. Para uma entrega mínima, usar o conjunto completo de Amostra/Data na pasta Data do ZIP de entrega. Conservar a BD de desenvolvimento. Se for necessário entregar o histórico, exportar também os dados adicionais para SQL e incluir os quatro recursos obrigatórios. Aplicar apenas o seed sobre os dados antigos não resolve DB04.

## Correções pendentes no middleware

- ERR02. Em DataRecordController.Create verificar que o corpo é um objeto e res-type é string antes de chamar GetString. Os quatro pedidos deram 500.
- ERR03. Validar URI absoluta, host e esquemas http, https ou mqtt antes do INSERT. Os três endpoints inválidos foram aceites.
- ERR04 e EXP02. Validar dt-expiration de ambos os tipos, conservar vazio como sem prazo e normalizar instantes com offset para UTC antes das comparações. Usar a mesma regra para filtrar subscrições e eliminar expirados. A suite adota 400 para entradas inválidas.
- DOC01. Documentar solid-discovery nos cinco GET. Obrigatório na raiz e opcional nos demais. DISC01 passou.
- Para MQTT instalar paho-mqtt 2.x e arrancar um broker local. Executar o comando seguinte quando o terminal estiver livre.

```bash
python Test/RegressionV2/regression.py --mqtt mqtt://localhost:1883 --pattern N03
```

Os restantes perfis mantêm os argumentos da primeira versão. Consultar --help. Os dois casos de notificações ainda precisam de ser repetidos contra o serviço real.
