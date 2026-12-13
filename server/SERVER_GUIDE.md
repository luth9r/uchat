# Полное руководство по серверу `uchat_server` (от «А» до «Я»)

> [!NOTE]
> Этот документ объясняет **всё**, как устроен сервер `uchat_server`, простым и понятным языком — от базовых понятий («что такое HTTP-запрос и база данных») до деталей архитектуры, криптографии, транзакций и реального времени (SSE). Все пути к файлам, названия классов и цифры взяты напрямую из актуального исходного кода.

---

## 1. Философия проекта: зачем и как он придуман

Главный принцип `Uchat` — **сервер является «слепым почтальоном» (Zero-Knowledge Relay)**.  
Представь, что ты пересылаешь другу запечатанные письма в железном сейфе через курьера. Курьер (сервер) знает, *от кого* и *кому* передать сейф, но **никогда не знает, что внутри**.

Из этой философии вытекают 5 жестких правил системы:

1. **Сервер не знает твоих паролей и переписок (E2E-шифрование):**
   - Клиент **не отправляет** обычный пароль на сервер. Вместо этого клиент локально вычисляет `ClientAuthHash` и шлёт его. Сервер ещё раз хэширует этот хэш с помощью `PBKDF2-SHA256` (100 000 итераций, случайная соль 16 байт, ключ 32 байта) в [`Pbkdf2PasswordHasher.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Infrastructure/Security/Pbkdf2PasswordHasher.cs) и сохраняет только результат.
   - Приватный ключ шифрования хранится на сервере только в зашифрованном клиентом виде (`EncryptedPrivateKey`). Сервер не может его расшифровать.
   - Текст сообщений (`Message.Content`) — это зашифрованная строка (до 4096 символов), которую сервер просто перекладывает из одной базы/канала в другой.
   - Для фото, видео и других файлов используется отдельный механизм **вложений (`Attachment`)**: клиент шифрует файл локально и загружает непрозрачный бинарный поток (`application/octet-stream`, до 50 МБ) на сервер, а в `Message.Content` передаёт зашифрованные метаданные (имя файла, ключ/nonce, тип медиа) вместе с `AttachmentId`. Сервер не видит ни содержимое файла, ни его настоящее имя.
   - Для гибридного постквантового обмена ключами (Hybrid Post-Quantum Key Exchange) в чате сервер лишь хранит и пересылает `KeyExchangePayload` (до 8192 символов) и `KeyExchangeInitiatorUserId` в [`Chat.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Domain/Chats/Chat.cs), не участвуя в самой криптографии.

2. **Полная анонимность (никаких email, телефонов и даже логинов):**
   - У пользователя в [`User.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Domain/Users/User.cs) нет ни имени, ни почты, ни телефона.
   - Единственный идентификатор пользователя — это `Id` типа `Guid` (UUID версии 7, создаваемый через `Guid.CreateVersion7()`).

3. **Закрытая сеть по инвайтам (Invite-Only):**
   - Нельзя просто зайти с улицы и зарегистрироваться, и нельзя написать случайному человеку без приглашения.
   - При самом первом запуске сервера (когда таблица `Users` пуста) сервер автоматически генерирует первый пригласительный код (`BootstrapInviteCode`) и рисует QR-код прямо в консоли (`uchat://invite/register/{code}`, срок жизни 30 дней) — см. [`DependencyInjection.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Infrastructure/DependencyInjection.cs#L67-L83).
   - Инвайты бывают двух типов (`InviteType`):
     - `Registration` — одноразовый билет на создание нового аккаунта.
     - `DirectChat` — одноразовый билет, чтобы два уже существующих пользователя создали личный чат 1-на-1.

4. **Эфемерные сессии (только в оперативной памяти):**
   - Сессии входа (токены) **не записываются в базу данных**. Они живут только в оперативной памяти сервера (`IMemoryCache`) в [`MemoryCacheSessionStore.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Infrastructure/Security/MemoryCacheSessionStore.cs).
   - У каждого пользователя может быть **только одна активная сессия** (один токен). При новом входе старый токен уничтожается, а старое подключение мгновенно отключается с событием `session.revoked`.
   - Если клиент потерял связь со стримом событий (SSE) и не переподключился за 30 секунд (`DisconnectGracePeriod`), сессия автоматически аннулируется. Также есть скользящий таймаут неактивности — 15 минут (`SessionSlidingTtl`).

5. **Минимум «магии» и жёсткий контроль ошибок:**
   - Вместо выбрасывания исключений (`throw new Exception(...)`) для обычных бизнес-ошибок («нет прав», «чат не найден», «инвайт истёк») используется паттерн **Result** ([`Result.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Domain/Common/Result.cs)).

---

## 2. Технологический стек (из чего собран сервер)

Если ты открыл проект впервые, вот словарь технологий, которые здесь используются:

| Технология / Пакет | Что это простыми словами | Зачем она в `uchat_server` |
| :--- | :--- | :--- |
| **.NET 9 / ASP.NET Core Minimal APIs** | Платформа от Microsoft для создания веб-серверов на C#. | Принимает HTTP-запросы от клиентов и отдаёт ответы. |
| **SQLite + EF Core (`AppDbContext`)** | Лёгкая база данных в одном файле (`uchat.db`) + ORM (переводчик из C#-объектов в SQL-запросы). | Хранит пользователей, чаты, участников чатов и сообщения. Работает в режиме `WAL` (Write-Ahead Logging) для быстрой параллельной работы. |
| **WolverineFx** | Умный «диспетчер сообщений» (Mediator) и менеджер транзакций. | Связывает HTTP-запросы с обработчиками (`Handler`), автоматически открывает/закрывает транзакции БД и рассылает доменные события. |
| **FluentValidation** | Библиотека для проверки входных данных. | Проверяет, чтобы строки не были пустыми, не превышали лимиты, а `Guid` не были нулевыми (`Guid.Empty`) ещё до запуска бизнес-логики. |
| **Server-Sent Events (SSE)** | Односторонний поток событий от сервера к клиенту поверх обычного HTTP. | Мгновенно доставляет уведомления о новых сообщениях, редактировании, удалении и обмене ключами. |
| **OpenAPI + Scalar** | Автоматическая документация API с красивым веб-интерфейсом. | Доступна по адресу `http://localhost:<port>/scalar/v1` — там можно посмотреть и потыкать все эндпоинты руками. |
| **QRCoder** | Генератор QR-кодов. | Рисует ASCII QR-код стартового инвайта прямо в терминале при первом запуске. |
| **xUnit + WebApplicationFactory** | Инструменты для автоматического тестирования. | 60 автотестов в `tests/uchat_server.Tests`, которые проверяют домен, хэндлеры и реальные HTTP-запросы. |

---

## 3. Общая архитектура: Vertical Slice Architecture + DDD

В классических проектах код часто делят по техническим слоям: папка `Controllers`, папка `Services`, папка `Repositories`. Проблема такого подхода в том, что для добавления одной кнопки приходится прыгать по 5 разным папкам.

В `uchat_server` используется **Vertical Slice Architecture (VSA — архитектура вертикальных срезов)** в связке с **Domain-Driven Design (DDD)**.

```
server/uchat_server/
├── Program.cs                  # Точка входа: настройка демона, Wolverine, БД, маршрутов
├── Domain/                     # ЯДРО: чистые бизнес-правила (не знают про HTTP и SQL)
│   ├── Common/                 # Базовые классы: Entity, Result, Error, Ensure, DomainConstraints
│   ├── Users/                  # Пользователь и интерфейсы безопасности (IPasswordHasher, ISessionStore)
│   ├── Chats/                  # Чат 1-на-1, участники (ChatMember) и обмен ключами
│   ├── Messages/               # Сообщение и доменные события (Sent, Edited, Deleted)
│   └── Invites/                # Одноразовые приглашения (Invite) и IInviteStore
├── Features/                   # СРЕЗЫ (Use Cases): каждая фича — один самодостаточный файл
│   ├── IEndpoint.cs            # Интерфейс авто-регистрации маршрутов через Reflection
│   ├── Auth/                   # RegisterUser, LoginUser, LogoutUser
│   ├── Users/                  # ChangePassword
│   ├── Invites/                # CreateInvite, AcceptChatInvite
│   ├── Chats/                  # GetChats, GetChatMessages, SetChatKeyExchange
│   ├── Messages/               # SendMessage, EditMessage, DeleteMessage, MessageNotificationHandlers
│   └── Events/                 # SubscribeEvents (SSE-поток)
└── Infrastructure/             # РЕАЛИЗАЦИЯ: всё, что касается внешнего мира (БД, память, HTTP, сеть)
    ├── DependencyInjection.cs  # Регистрация всех сервисов и инициализация БД + стартового инвайта
    ├── Daemon/                 # DaemonLauncher: запуск сервера на нужном порту и фоновый режим (--daemon)
    ├── Http/                   # Обработка ошибок (GlobalExceptionHandler), Result -> HTTP, валидация
    ├── Networking/             # SsePushNotifier: рассылка событий в реальном времени
    ├── Persistence/            # AppDbContext, конфигурации таблиц EF Core, миграции, MemoryCacheInviteStore
    └── Security/               # MemoryCacheSessionStore, Pbkdf2PasswordHasher, SessionTokenAuthenticationHandler
```

И ещё есть общий проект **`shared/uchat.Contracts`**, на который ссылаются и сервер, и клиент! В нём лежат:
- [`ApiRoutes.cs`](file:///home/luther/Projects/Campus2026/Uchat/shared/uchat.Contracts/ApiRoutes.cs) — все URL-адреса API (чтобы клиент и сервер не ошиблись в опечатках).
- `AuthContracts.cs`, `ChatContracts.cs`, `InviteContracts.cs`, `SharedTypes.cs` — общие DTO-записи (`record`), форматы запросов/ответов и константы типов событий (`ChatEventTypes`).

---

## 4. Как проходит один HTTP-запрос от клиента к серверу (Жизненный цикл)

Допустим, пользователь отправляет сообщение (`POST /api/chats/{chatId}/messages`). Вот что происходит шаг за шагом:

```mermaid
flowchart LR
    A["Клиент<br/>HTTP POST + Bearer Token"] --> B["GlobalExceptionHandler<br/>(ловит сбои и ValidationException)"]
    B --> C["SessionTokenAuthenticationHandler<br/>(проверяет токен в MemoryCache)"]
    C --> D["Minimal API Endpoint<br/>(SendMessage.Endpoint)"]
    D --> E["Wolverine IMessageBus<br/>bus.InvokeAsync(Command)"]
    E --> F["FluentValidation<br/>(SendMessage.Validator)"]
    F --> G["Wolverine Transaction<br/>(открывает транзакцию SQLite)"]
    G --> H["SendMessageHandler<br/>(проверяет членство, вызывает Message.Create)"]
    H --> I["AppDbContext.SaveChangesAsync()<br/>(пишет в SQLite)"]
    I --> J["Wolverine Outbox / DomainEvents<br/>(публикует MessageSentDomainEvent)"]
    J --> K["MessageNotificationHandler<br/>(вызывает SsePushNotifier)"]
    K --> L["SSE-потоки участников чата<br/>(мгновенный push)"]
    H --> M["ResultExtensions.ToHttpResult()<br/>(201 Created или ProblemDetails)"]
```

### Разберём каждый этап подробно:

1. **Аутентификация ([`SessionTokenAuthenticationHandler.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Infrastructure/Security/SessionTokenAuthenticationHandler.cs)):**
   - Сервер смотрит заголовок `Authorization: Bearer <токен>`.
   - Идёт в `MemoryCacheSessionStore` и проверяет, существует ли такой токен.
   - Если токена нет или он истёк, для защищённых эндпоинтов (помеченных `.RequireAuthorization()`) возвращается `401 Unauthorized` с JSON в формате `ProblemDetails` и `errorCode: "Session.Unauthorized"`.
   - Если всё ок — в `ClaimsPrincipal` записывается `ClaimTypes.NameIdentifier = userId`.

2. **Minimal API Endpoint (`Features/.../*.cs`):**
   - При старте приложения [`EndpointRegistrationExtensions.MapEndpoints()`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Features/IEndpoint.cs) находит все классы, реализующие `IEndpoint`, и регистрирует их маршруты.
   - Эндпоинт берет `userId` из токена (`user.GetUserId()`), собирает `Command` (или `Query`) и передаёт её в шину `IMessageBus` (Wolverine).

3. **Wolverine Pipeline (`Program.cs`):**
   В [`Program.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Program.cs#L37-L45) настроены три суперспособности Wolverine:
   - `opts.UseFluentValidation()` — автоматически находит `Validator` для команды. Если данные кривые (например, пустое сообщение или длина > 4096), выбрасывается `ValidationException`, который перехватывает [`GlobalExceptionHandler.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Infrastructure/Http/GlobalExceptionHandler.cs) и превращает в красивый `400 Bad Request` (`errorCode: "Validation.Failed"`).
   - `opts.UseEntityFrameworkCoreTransactions()` + `opts.Policies.AutoApplyTransactions()` — автоматически оборачивает выполнение обработчика в транзакцию БД.
   - `opts.PublishDomainEventsFromEntityFrameworkCore<Entity>(e => e.DomainEvents)` — после сохранения в БД Wolverine сам забирает все доменные события из сущностей (`Entity.DomainEvents`) и вызывает их обработчики (например, `MessageNotificationHandler`).

4. **Domain Layer (Бизнес-логика):**
   - Хэндлер не меняет поля сущностей напрямую (`message.Content = ...` запрещено, сеттеры `private set`).
   - Он вызывает методы самой сущности: `Message.Create(...)`, `message.Edit(...)`, `chat.SetKeyExchange(...)`, `invite.Consume(...)`.
   - Если правило нарушено (например, редактирует не автор, или ключ обмена уже установлен), метод возвращает `Result.Failure(Error)`.

5. **Превращение `Result` в HTTP-ответ ([`ResultExtensions.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Infrastructure/Http/ResultExtensions.cs)):**
   - Успех (`IsSuccess`): `200 OK`, `201 Created` или `204 No Content`.
   - Ошибка (`IsFailure`): автоматически переводится в нужный HTTP-код по `ErrorType`:
     - `Validation` → `400 Bad Request`
     - `Unauthorized` → `401 Unauthorized`
     - `Forbidden` → `403 Forbidden`
     - `NotFound` → `404 Not Found`
     - `Conflict` → `409 Conflict`
   - В тело ошибки всегда добавляется машиночитаемый `"errorCode"` (например, `"Chat.KeyExchangeAlreadySet"` или `"Message.NotAuthor"`).

---

## 5. Доменная модель и база данных (Что и как хранится)

В [`AppDbContext.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Infrastructure/Persistence/AppDbContext.cs) есть 4 таблицы (плюс служебные таблицы Wolverine для надёжной доставки сообщений в SQLite):

### Таблица `Users` ([`User.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Domain/Users/User.cs))
- `Id` (`Guid`, UUIDv7) — первичный ключ и публичный идентификатор пользователя.
- `PasswordHash` (`string`, макс. 256) — PBKDF2-хэш от клиентского `ClientAuthHash`.
- `PublicKey` (`string`, макс. 4096) — публичный ключ пользователя для шифрования.
- `EncryptedPrivateKey` (`string`, макс. 8192) — зашифрованный приватный ключ (чтобы пользователь мог восстановить доступ с другого устройства, зная свой пароль).

### Таблица `Chats` ([`Chat.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Domain/Chats/Chat.cs))
- `Id` (`Guid`, UUIDv7) — ID чата.
- `KeyExchangeInitiatorUserId` (`Guid?`, nullable) — кто из двух участников первым отправил пакет обмена ключами.
- `KeyExchangePayload` (`string?`, nullable, макс. 8192) — данные гибридного постквантового обмена ключами. Устанавливается **один раз** через `SetKeyExchange`; повторная попытка вернёт `409 Conflict` (`Chat.KeyExchangeAlreadySet`).

### Таблица `ChatMembers`
- Связующая таблица (чат 1-на-1 всегда имеет ровно 2 записи): `ChatId` + `UserId`.

### Таблица `Messages` ([`Message.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Domain/Messages/Message.cs))
- `Id` (`Guid`, UUIDv7, привязан ко времени `SentAtUtc`!) — это важно! Так как UUIDv7 содержит в себе метку времени, сообщения **естественным образом сортируются по времени** прямо по `Id`, что идеально для курсорной пагинации (`beforeId`).
- `ChatId` (`Guid`) — в какой чат отправлено.
- `SenderId` (`Guid`) — кто отправил.
- `Content` (`string`, макс. 4096) — зашифрованный текст сообщения. При удалении (`Delete`) очищается в `string.Empty`.
- `SentAtUtc` (`DateTime`) — время отправки в UTC.
- `IsEdited` (`bool`) — флаг редактирования.
- `IsDeleted` (`bool`) — мягкое удаление (Soft Delete): запись остаётся в БД с пустым текстом и `IsDeleted = true`, чтобы оба участника видели, что сообщение удалено.

### Таблица `Attachments` и модуль `uchat_blob` (Pre-Signed URLs)
- В SQLite хранятся только метаданные вложения ([`Attachment.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Domain/Attachments/Attachment.cs)): `Id` (UUIDv7), `ChatId`, `UploaderId`, `SizeBytes` (до 50 МБ), `ContentType`, `CreatedAtUtc`.
- Загрузка и скачивание файлов работают по **production-ready схеме Pre-Signed URLs** (как в S3) через отдельный модуль **`server/uchat_blob`**:
  1. Клиент запрашивает у `uchat_server` разрешение (`POST /api/chats/{chatId}/attachments`), получая одноразовую подписанную **HMAC-SHA256** ссылку `UploadUrl` (срок жизни 5 минут, привязана к `AttachmentId` и максимальному размеру).
  2. Клиент загружает зашифрованные байты напрямую по `PUT /blob/upload/{blobId}?exp=...&maxBytes=...&sig=...` в [`BlobEndpoints.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_blob/BlobEndpoints.cs), где [`HmacBlobUrlSigner`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_blob/HmacBlobUrlSigner.cs) проверяет подпись за константное время (`FixedTimeEquals`), а [`LocalFileBlobStore`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_blob/LocalFileBlobStore.cs) сохраняет `{blobId:N}.bin`.
  3. Для скачивания клиент запрашивает `GET /api/attachments/{attachmentId}` → получает `DownloadUrl` (TTL 10 минут) → качает по `GET /blob/download/{blobId}?exp=...&sig=...` с поддержкой HTTP Range (перемотка видео).
- При удалении сообщения (`DeleteMessage`) связанный файл автоматически удаляется с диска, а `Message.AttachmentId` очищается.

### Временное хранилище (RAM, не БД):
- **Инвайты (`MemoryCacheInviteStore`):** хранятся с ключом `invite:{Type}:{Code}` и абсолютным временем жизни (`AbsoluteExpiration`). При использовании инвайт сразу удаляется из кэша (строго одноразовый).
- **Сессии (`MemoryCacheSessionStore`):** хранятся в двух связных ключах `session:user:{userId}` и `session:token:{token}` со скользящим временем жизни 15 минут. Защищены `Lock _gate` от гонок потоков (race conditions).

---

## 6. Полная карта API-эндпоинтов

Все маршруты описаны в [`ApiRoutes.cs`](file:///home/luther/Projects/Campus2026/Uchat/shared/uchat.Contracts/ApiRoutes.cs):

### Аутентификация и профиль
| Метод и URL | Нужен ли токен | Что делает |
| :--- | :---: | :--- |
| `POST /api/auth/register` | Нет | Проверяет `Registration`-инвайт, создаёт `User`, хэширует `ClientAuthHash`, выдаёт первую сессию (`201 Created`). |
| `POST /api/auth/login` | Нет | Ищет `User` по `UserId`, проверяет пароль, **разрывает старую SSE-сессию**, выдаёт новый токен (`200 OK`). |
| `POST /api/auth/logout` | Да | Отзывает токен в `MemoryCacheSessionStore` и закрывает SSE-подключение (`204 No Content`). |
| `PUT /api/me/password` | Да | Проверяет старый `ClientAuthHash`, сохраняет новый хэш пароля и новый `EncryptedPrivateKey` (`204 No Content`). |

### Инвайты
| Метод и URL | Нужен ли токен | Что делает |
| :--- | :---: | :--- |
| `POST /api/invites` | Да | Создаёт новый одноразовый инвайт (`Registration` или `DirectChat`) со сроком жизни (по умолчанию/ограничениям). |
| `POST /api/invites/accept` | Да | Принимает `DirectChat`-инвайт. Нельзя принять свой же инвайт! Если чата между этими двумя людьми ещё нет — создаёт `Chat` с двумя `ChatMember` и пушит событие `chat.created`. |

### Чаты и ключи
| Метод и URL | Нужен ли токен | Что делает |
| :--- | :---: | :--- |
| `GET /api/chats` | Да | Возвращает список чатов пользователя с `PeerUserId`, `PeerPublicKey`, временем последнего сообщения и данными `KeyExchange` (`KeyExchangeInitiatorUserId`, `KeyExchangePayload`). |
| `PUT /api/chats/{chatId}/key-exchange` | Да | Сохраняет `KeyExchangePayload` для чата (если ещё не задан и пользователь — участник чата) и рассылает SSE-событие `chat.key_updated`. |
| `GET /api/chats/{chatId}/messages?beforeId=...&limit=...` | Да | Курсорная пагинация истории сообщений чата. |

### Сообщения и медиа-вложения (Pre-Signed URLs)
| Метод и URL | Нужен ли токен | Что делает |
| :--- | :---: | :--- |
| `POST /api/chats/{chatId}/attachments` | Да | Создаёт запись `Attachment` и выдаёт подписанный `UploadUrl` (TTL 5 мин) для прямой загрузки в `uchat_blob`. |
| `PUT /blob/upload/{blobId}?exp=...&maxBytes=...&sig=...` | Нет (HMAC) | Прямая потоковая загрузка зашифрованного бинарника в `uchat_blob` с проверкой HMAC-подписи и лимита размера. |
| `GET /api/attachments/{attachmentId}` | Да | Проверяет членство в чате и выдаёт подписанный `DownloadUrl` (TTL 10 мин). |
| `GET /blob/download/{blobId}?exp=...&sig=...` | Нет (HMAC) | Прямое скачивание из `uchat_blob` с поддержкой HTTP Range (для стриминга/перемотки видео). |
| `POST /api/chats/{chatId}/messages` | Да | Создаёт сообщение (опционально с `AttachmentId` из того же чата, если blob уже загружен), сохраняет в БД, пушит `message.sent` в SSE. |
| `PUT /api/messages/{messageId}` | Да | Редактирует сообщение (только автор, если не удалено), пушит `message.edited` в SSE. |
| `DELETE /api/messages/{messageId}` | Да | Мягко удаляет сообщение (только автор), затирает `Content`, удаляет файл вложения с диска, пушит `message.deleted` в SSE. |

### Реальное время (SSE)
| Метод и URL | Нужен ли токен | Что делает |
| :--- | :---: | :--- |
| `GET /api/events` | Да | Открывает бесконечный поток `text/event-stream`. Каждые 25 секунд шлёт `: keepalive` и продлевает сессию (`sessionStore.Touch(userId)`). |

---

## 7. Как работает реальное время (`SsePushNotifier`)

Вместо WebSockets сервер использует **Server-Sent Events (SSE)** в [`SsePushNotifier.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Infrastructure/Networking/SsePushNotifier.cs):
- Это обычный HTTP GET-запрос `/api/events`, который не закрывается.
- Для каждого подключения создаётся ограниченный канал `Channel<SseEvent>` на 256 сообщений (`BoundedChannelFullMode.DropOldest`, чтобы медленный клиент не положил сервер по памяти).
- Когда в чате происходит событие (`chat.created`, `chat.key_updated`, `message.sent`, `message.edited`, `message.deleted`), сервер находит в БД участников этого `ChatId` и кладёт событие в их каналы.
- Фоновый цикл читает канал и отправляет клиенту кадр формата:
  ```text
  id: <guid>
  event: <EventType>
  data: {"ChatId":"...","Payload":{...}}

  ```
- Если 25 секунд ничего не происходит, сервер шлёт комментарий `: keepalive\n\n` и обновляет таймер сессии.
- Когда клиент отваливается (`finally`), запускается таймер на 30 секунд (`RevokeAfterGracePeriodAsync`). Если клиент за 30 секунд не переподключился — токен сессии удаляется из памяти.

---

## 8. Запуск сервера и режим демона (`DaemonLauncher`)

В [`Program.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Program.cs) и [`DaemonLauncher.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Infrastructure/Daemon/DaemonLauncher.cs) реализован консольный запуск:

- **Обязательный аргумент — порт:** `uchat_server <port>` (от `1` до `65535`). Сервер слушает на `http://0.0.0.0:{port}`.
- **Фоновый режим (`--daemon`):** если передать `--daemon`, родительский процесс сам перезапускает себя в фоне с флагом `--daemonized` (без окна и с перенаправленными потоками), печатает `PID` нового процесса и ссылку на Scalar API Reference (`http://localhost:{port}/scalar/v1`), после чего завершается.
- **Тестовый режим:** переменная окружения `UCHAT_TEST_HOST=1` отключает парсинг порта из CLI, чтобы интеграционные тесты могли поднимать сервер в памяти через `WebApplicationFactory`.

---

## 9. Ограничения домена (`DomainConstraints`)

Все лимиты сведены в один файл [`DomainConstraints.cs`](file:///home/luther/Projects/Campus2026/Uchat/server/uchat_server/Domain/Common/DomainConstraints.cs):
- `ClientAuthHashMinLength` = **8** символов
- `PasswordHashMaxLength` = **256** символов
- `PublicKeyMaxLength` = **4096** символов
- `EncryptedPrivateKeyMaxLength` = **8192** символов
- `KeyExchangePayloadMaxLength` = **8192** символов
- `InviteCodeMaxLength` = **64** символа
- `MessageMaxLength` = **4096** символов

---

## 10. Как устроены тесты (`tests/uchat_server.Tests`)

Сервер покрыт **60 автотестами**, которые делятся на 3 уровня:
1. **Domain-тесты (`Domain/*Tests.cs`)** — проверяют чистую бизнес-логику сущностей `User`, `Chat`, `Message`, `Invite` без базы данных и HTTP.
2. **Feature-тесты (`Features/*Tests.cs`)** — проверяют конкретные хэндлеры и хранилища (включая `SetChatKeyExchangeTests`, `MemoryCacheSessionStoreTests` и др.) на настоящей SQLite в памяти (`SqliteTestBase`).
3. **Integration-тесты (`Integration/*Tests.cs`)** — поднимают весь ASP.NET Core сервер целиком через `UchatWebApplicationFactory` и прогоняют полный пользовательский сценарий (`FullApplicationFlowTests`): регистрация → логин → инвайт в чат → обмен сообщениями → SSE-события → смена пароля → выход.

Запустить все тесты сервера можно одной командой:
```bash
dotnet test tests/uchat_server.Tests/uchat_server.Tests.csproj
```
