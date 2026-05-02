# LoadBalancer Project Context

Документ описывает текущее состояние проекта, чтобы быстро восстановить контекст в будущих чатах.

## Общая идея

Проект моделирует балансировщик shard-БД PostgreSQL. Есть центральный `LoadBalancer`, три PostgreSQL shard-а и по одному
`LoadBalancer.Sidecar` рядом с каждым shard-ом.

Sidecar отвечает за свой shard:

- применяет EF migrations;
- seed-ит тестовые данные;
- собирает метрики shard-а;
- отправляет метрики в `LoadBalancer`;
- получает migration plan;
- если он source-sidecar, переносит tenant-а на target-sidecar.

`LoadBalancer` не переносит данные сам. Он только хранит метрики, оценивает дисбаланс, создает migration plan, выдает
lease и оценивает результат завершенной миграции.

## Docker-инфраструктура

`docker-compose.yml` поднимает:

- `loadbalancer` / `loadbalancer-api`
- `postgres-shard-1`
- `postgres-shard-2`
- `postgres-shard-3`
- `shard-sidecar-1`
- `shard-sidecar-2`
- `shard-sidecar-3`

PostgreSQL контейнеры ограничены:

- CPU: `0.30`
- RAM: `1024m`

Sidecar-и слушают внутренний порт `8081` в docker-сети. Наружу порт не публикуется.

## Данные

Sidecar использует EF Core и создает две таблицы:

- `users`
- `sim_cards`

Seed выполняется идемпотентно: если данные уже есть, повторно они не создаются.

Тестовые tenant-ы:

- `shard-1`: `tenant-a`, `tenant-b`, `tenant-c`
- `shard-2`: `tenant-d`, `tenant-e`, `tenant-f`
- `shard-3`: `tenant-g`, `tenant-h`, `tenant-i`

Размеры tenant-ов намеренно разные, чтобы миграционный сценарий было проще проверять.

## Метрики

Sidecar отправляет в `LoadBalancer` `ShardMetricsInput`:

- `ShardId`
- `CpuUsage`
- `RamUsage`
- `IoUsage`
- `RequestLoadRatio`
- `CapturedAtUtc`
- `Tenants`

CPU/RAM собираются через Docker API из контейнера PostgreSQL, к которому привязан sidecar.

IO и request load пока считаются через PostgreSQL runtime-метрики.

Tenant metrics сейчас считаются из EF-таблиц:

- `LoadShare`
- `RequestShare`
- `DataSizeGb`

На текущем этапе это proxy по количеству записей tenant-а, а не реальные пользовательские request counters.

## Формула веса shard-а

`LoadBalancer` нормализует входные метрики и считает вес shard-а:

```text
Weight =
    Alpha * CpuUsage +
    Beta  * RamUsage +
    Gamma * IoUsage +
    Delta * RequestLoadRatio
```

Текущие коэффициенты по умолчанию:

```text
Alpha = 0.467
Beta  = 0.140
Gamma = 0.277
Delta = 0.116
```

Дисбаланс:

```text
D = (maxWeight - minWeight) / avgWeight
```

Если `D > tau`, балансировщик может создать migration plan.

## Migration plan lifecycle

У migration plan есть статусы:

- `Pending`
- `InProgress`
- `Completed`
- `Failed`

Также есть lease:

- `LeaseOwner`
- `LeaseExpiresAtUtc`

Sidecar должен сначала взять lease через:

```http
POST /api/migrations/plans/{planId}/lease
```

Только source-sidecar берет lease и исполняет план.

## Миграционный flow

Когда source-sidecar получил lease:

1. Снимает метрики source до миграции.
2. Запрашивает метрики target до миграции:
   ```http
   GET /internal/metrics/current
   ```
3. Экспортирует tenant-а из своей БД через `ITenantMigrationExporter`.
4. Вызывает target-sidecar:
   ```http
   POST /internal/migrations/import
   ```
5. Target-sidecar импортирует данные через `ITenantMigrationImporter`.
6. Source-sidecar удаляет tenant-а у себя через `ITenantMigrationCleaner`.
7. Снимает source/target метрики после миграции.
8. Отправляет completion callback:
   ```http
   POST /api/migrations/plans/{planId}/complete
   ```

Импорт идемпотентный по `Id`: если `user` или `sim_card` уже есть в target-БД, запись пропускается.

## Оценка миграции

После завершения миграции `LoadBalancer` считает:

```text
DeltaP =
    K1 * dBeforeMinusAfter -
    K2 * migrationCost
```

Где:

- `dBeforeMinusAfter` - насколько уменьшился дисбаланс;
- `migrationCost` - оценка стоимости переноса tenant-а;
- `K1 = 0.4`;
- `K2 = 0.2`.

Если:

```text
DeltaP > SuccessThreshold  => Successful
DeltaP < -SuccessThreshold => Failed
иначе                       => Neutral
```

`SuccessThreshold = 0.05`.

Важно: `Failed` здесь означает плохой эффект миграции по формуле, а не обязательно ошибку переноса данных.

## Adaptive tau

Начальное значение:

```text
Tau = 0.30
```

Границы:

```text
TauLow  = 0.15
TauHigh = 0.60
```

После завершения миграции `tau` меняется пропорционально силе результата:

```text
adjustment = TauLearningRate * Abs(DeltaP)
```

С ограничением:

```text
MinTauAdjustmentStep = 0.002
MaxTauAdjustmentStep = 0.03
```

Правила:

```text
Successful => tau - adjustment
Failed     => tau + adjustment
Neutral    => tau без изменений
```

Текущий `TauLearningRate = 0.10`.

## Основные команды

Поднять окружение:

```powershell
docker compose up --build -d
```

Поднять с чистыми БД:

```powershell
docker compose down -v
docker compose up --build -d
```

Проверить контейнеры:

```powershell
docker compose ps
```

Проверить планы:

```powershell
curl.exe -s http://localhost:8080/api/migrations/plans
```

Проверить tenant-ов в shard-е:

```powershell
docker compose exec -T postgres-shard-1 psql -U postgres -d shard1db -c "select tenant_id, count(*) from users group by tenant_id order by tenant_id;"
docker compose exec -T postgres-shard-2 psql -U postgres -d shard2db -c "select tenant_id, count(*) from users group by tenant_id order by tenant_id;"
docker compose exec -T postgres-shard-3 psql -U postgres -d shard3db -c "select tenant_id, count(*) from users group by tenant_id order by tenant_id;"
```

Сборка:

```powershell
dotnet build LoadBalancer.sln
```

Проверка compose:

```powershell
docker compose config --quiet
```

## Что уже проверялось

Проверялись:

- чистый старт окружения;
- EF migrations;
- idempotent seed;
- публикация метрик sidecar-ами;
- periodic evaluation в `LoadBalancer`;
- lease migration plan-а;
- реальный перенос tenant-а между PostgreSQL shard-ами;
- completion callback;
- изменение `tau`.

## Известные ограничения

1. Нет durable migration journal в sidecar.
   Если процесс упадет между import/delete/complete, восстановление пока не гарантировано.

2. `Failed` plan сейчас может означать плохую оценку эффекта, а не ошибку исполнения.
   Лучше разделить:
    - execution status;
    - evaluation outcome.

3. Нет полноценного retry/fail lifecycle.
   Ошибки sidecar логируются, но план не всегда переводится в `Failed`.

4. Нет защиты от stale/duplicate plan.
   В тесте с искусственным batch-ом был создан повторный план на tenant-а, который уже был перенесен.

5. Tenant load/request share пока proxy по количеству записей.
   Для реальной системы нужны request counters по tenant-ам.

6. Нет генератора нагрузки.
   Без него CPU/RAM/IO могут быть слишком статичными или шумными.

7. Планы и история метрик в `LoadBalancer` хранятся in-memory.
   При рестарте они теряются.

8. Internal sidecar endpoints пока без авторизации.

## Ближайшие разумные доработки

### 1. Добавить `Failed` lifecycle для migration plan

Сейчас sidecar при ошибке исполнения плана пишет warning в лог и повторяет попытку позже. Но сам план в `LoadBalancer`
не всегда переводится в явное состояние `Failed`.

Почему важно:

- зависшие `InProgress` планы мешают созданию новых планов;
- по API трудно понять, план реально выполняется или уже сломан;
- retry без явного fail-state может бесконечно повторять невыполнимую миграцию.

Минимальная реализация:

- добавить request:
  ```csharp
  public sealed record FailMigrationPlanRequest(
      string FailedBy,
      string Reason);
  ```
- добавить endpoint:
  ```http
  POST /api/migrations/plans/{planId}/fail
  ```
- в `MigrationPlanResponse` использовать `Status = Failed`;
- очищать `LeaseExpiresAtUtc`;
- сохранять причину ошибки, например `FailureReason`, `FailedAtUtc`, `FailedBy`.

Sidecar должен вызывать этот endpoint, если:

- tenant не найден на source shard-е;
- target-sidecar недоступен;
- import вернул ошибку;
- delete source tenant-а упал;
- completion callback был отвергнут.

### 2. Добавить migration journal в sidecar

Сейчас перенос tenant-а состоит из нескольких шагов:

```text
export -> import target -> delete source -> complete plan
```

Если sidecar упадет между шагами, система не сможет надежно понять, где остановилась миграция.

Почему важно:

- если упасть после import, но до delete, tenant будет в двух shard-ах;
- если упасть после delete, но до complete, данные уже перенесены, но LoadBalancer считает план активным;
- после рестарта sidecar не знает, можно ли безопасно продолжить.

Минимальная реализация:

- добавить EF-таблицу `migration_journal`;
- поля:
  ```text
  plan_id
  tenant_id
  source_shard_id
  target_shard_id
  status
  exported_at_utc
  imported_at_utc
  source_deleted_at_utc
  completed_at_utc
  last_error
  updated_at_utc
  ```
- перед каждым шагом обновлять journal;
- при старте sidecar искать незавершенные journal-записи и решать:
    - продолжить;
    - пометить failed;
    - запросить состояние плана у LoadBalancer.

Минимальные статусы journal:

```text
Started
Exported
ImportedToTarget
DeletedFromSource
Completed
Failed
```

### 3. Добавить cooldown после завершенной миграции

Сейчас после `Completed` планов LoadBalancer может уже на следующем evaluation создать новый план.

Почему важно:

- метрики после переноса не стабилизируются мгновенно;
- sidecar-и отправляют метрики независимо друг от друга;
- CPU/RAM/IO могут шуметь;
- можно получить серию лишних миграций.

Минимальная реализация:

- добавить настройку:
  ```json
  "MigrationCooldownSeconds": 120
  ```
- хранить в `LoadBalancer` время последнего завершенного/failed плана;
- в `EvaluateCurrentStateAsync` не создавать новый план, если cooldown еще активен.

Важно: evaluation можно продолжать считать и логировать, но `planCreated` должен быть `false`.

### 4. Защититься от stale/duplicate migration plan

Во время теста был создан повторный план на `tenant-a`, хотя `tenant-a` уже был перенесен из source shard-а. Причина: в
LoadBalancer попал stale batch метрик, где `tenant-a` еще числился на старом shard-е.

Почему важно:

- source-sidecar получает невыполнимый план;
- план зависает или уходит в retry;
- можно получить повторные переносы туда-сюда.

Минимальные защиты:

- перед исполнением source-sidecar проверяет, что tenant существует в source-БД;
- если tenant отсутствует, вызывает `/fail`;
- LoadBalancer не создает новый план для tenant-а, если уже есть активный или недавно завершенный план с тем же
  tenant-id;
- добавить memory-cache последних миграций:
  ```text
  tenant_id -> migrated_at_utc
  ```
- настройка:
  ```json
  "TenantMigrationCooldownSeconds": 600
  ```

Более правильная защита:

- LoadBalancer должен сверять план только по свежим sidecar-метрикам;
- не принимать слишком старые `CapturedAtUtc`;
- не строить план, если свежесть метрик у shard-ов отличается слишком сильно.

### 5. Разделить `ExecutionStatus` и `EvaluationOutcome`

Сейчас `MigrationOutcome.Failed` означает, что миграция плохо повлияла на баланс по формуле `DeltaP`. Но это звучит как
будто перенос данных сломался.

Почему важно:

- `tenant-a` был физически перенесен успешно, но получил `Outcome=Failed`;
- это путает диагностику;
- системная ошибка и плохое решение балансировщика должны быть разными сущностями.

Предлагаемая модель:

```text
ExecutionStatus:
  Pending
  InProgress
  Completed
  Failed

EvaluationOutcome:
  Beneficial
  Neutral
  Harmful
```

Тогда:

- import/delete/complete без ошибок => `ExecutionStatus = Completed`;
- `DeltaP < -SuccessThreshold` => `EvaluationOutcome = Harmful`;
- настоящая ошибка выполнения => `ExecutionStatus = Failed`.

Минимальная реализация:

- переименовать текущий `MigrationOutcome` или добавить новый enum;
- в `MigrationEvaluationResponse` хранить именно оценочный outcome;
- в `MigrationPlanResponse.Status` хранить execution status.

### 6. Добавить генератор нагрузки

Сейчас без реальных пользователей runtime-метрики CPU/RAM/IO либо почти статичные, либо зависят от шума
Docker/PostgreSQL.

Почему важно:

- трудно стабильно воспроизводить дисбаланс;
- миграции могут не запускаться без искусственных batch-ов;
- request share tenant-а сейчас proxy по количеству записей, а не реальная нагрузка.

Минимальная реализация:

- добавить в sidecar `SyntheticLoadWorker`;
- включать через конфиг:
  ```json
  "SyntheticLoad": {
    "Enabled": true,
    "IntervalMs": 200,
    "Parallelism": 2,
    "ReadRatio": 0.8,
    "WriteRatio": 0.2
  }
  ```
- worker выполняет read/write SQL по tenant-ам текущего shard-а;
- нагрузку распределять неравномерно, например:
  ```text
  tenant-a: 70%
  tenant-b: 20%
  tenant-c: 10%
  ```

После этого можно считать реальные request counters по tenant-ам внутри sidecar.

### 7. Сделать batch/streaming export/import

Сейчас `ITenantMigrationExporter` выгружает всего tenant-а в память и отправляет одним JSON-пакетом.

Почему важно:

- для тестовых данных это нормально;
- для больших tenant-ов можно упереться в память, размер HTTP body и таймауты;
- retry большого пакета дорогой.

Минимальная реализация:

- добавить batch endpoints:
  ```http
  POST /internal/migrations/import/users
  POST /internal/migrations/import/sim-cards
  POST /internal/migrations/import/commit
  ```
- exporter читает данные страницами:
  ```text
  pageSize = 500 или 1000
  ```
- importer пишет каждую страницу идемпотентно;
- journal фиксирует прогресс по batch-ам.

Более поздний вариант:

- streaming через NDJSON или gRPC;
- bulk insert/upsert вместо EF `AddRange`.

### 8. Персистентное хранилище для LoadBalancer

Сейчас планы и история метрик в `LoadBalancer` хранятся in-memory.

Почему важно:

- при рестарте LoadBalancer теряет историю;
- active plan может быть потерян, хотя sidecar его выполняет;
- невозможно анализировать историю миграций.

Минимальная реализация:

- добавить PostgreSQL или SQLite для LoadBalancer;
- сохранить:
    - shard metric snapshots;
    - migration plans;
    - lease state;
    - completion evaluations;
    - current adaptive tau.

Для локального проекта проще начать с SQLite/PostgreSQL через EF Core.

### 9. Защитить internal sidecar endpoints

Сейчас endpoints:

```http
GET  /internal/metrics/current
POST /internal/migrations/import
POST /internal/migrations/export
```

доступны внутри docker-сети без авторизации.

Почему важно:

- любой контейнер в сети может вызвать import;
- можно случайно импортировать некорректный пакет;
- в реальной инфраструктуре это недопустимо.

Минимальная реализация:

- добавить shared secret:
  ```json
  "InternalApiToken": "..."
  ```
- sidecar-to-sidecar client отправляет header:
  ```http
  X-Sidecar-Token: ...
  ```
- internal endpoints проверяют токен.

Позже можно заменить на mTLS или service mesh identity.

### 10. Улучшить выбор tenant-а для миграции

Сейчас candidate выбирается как tenant с максимальным `LoadShare`, затем `RequestShare` на самом тяжелом shard-е.

Почему важно:

- самый крупный tenant не всегда лучший кандидат;
- перенос слишком большого tenant-а может ухудшить баланс;
- пример: `tenant-a` был перенесен успешно технически, но оценка эффекта была `Harmful/Failed`.

Лучше выбирать tenant-а через симуляцию:

1. Для каждого tenant-а source shard-а рассчитать ожидаемые веса source/target после переноса.
2. Посчитать expected disbalance.
3. Оценить expected migration cost.
4. Выбрать tenant-а с лучшим expected `DeltaP`.

Минимальная формула выбора:

```text
expectedDelta =
    K1 * (currentDisbalance - expectedDisbalanceAfter) -
    K2 * estimatedMigrationCost
```

Создавать план только если:

```text
expectedDelta > 0
```

Это должно снизить число вредных миграций.
