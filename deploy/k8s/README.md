# Лаб. 10 — ручне розгортання в Kubernetes (Docker Desktop)

Власні маніфести для **gateway**, **catalog-api** і **auth-api** (видає JWT, без якого Gateway відповідає 401) та мінімальної інфраструктури, яка їм потрібна (SQL Server, Redis, RabbitMQ). Повну платформу розгортає Aspir8 — `Platform.AppHost/aspirate-output` (README кореня, розділ «Лаб. 10»).

| Файл | Що в ньому |
|---|---|
| `catalog-api-deployment.yaml`, `gateway-deployment.yaml`, `auth-api-deployment.yaml` | Deployment: 2 репліки (auth-api — 1), `imagePullPolicy: IfNotPresent`, `containerPort: 8080`, проби `/health/live` (liveness) і `/health/ready` (readiness) з Лаб. 07, `envFrom` ConfigMap + Secret |
| `catalog-api-service.yaml`, `gateway-service.yaml`, `auth-api-service.yaml` | Service `ClusterIP`: `port 80 → targetPort 8080`, ім'я Service = DNS-ім'я (`http://catalog-api`) |
| `infrastructure-deployment.yaml`, `infrastructure-service.yaml` | SQL Server (дані в PVC `sql-data` — бази переживають перезапуск пода), Redis, RabbitMQ (DNS: `sql`, `redis`, `rabbitmq`) |
| `configmap.yaml` | `gateway-config` (адреси сервісів `services__catalog-api__http__0 = http://catalog-api`), `catalog-config`, `auth-config` |

Паролі, рядки підключення й ключ підпису JWT **не зберігаються в YAML у репозиторії**: Secrets створюються командою `kubectl create secret` (нижче) зі змінних оточення.

## 1. Образи (багатоетапні Dockerfile)

```powershell
docker build -t catalog-api:v1 -f Services/Catalog/Catalog.Api/Dockerfile .
docker build -t gateway:v1     -f Platform.ApiGateway/Dockerfile .
docker build -t auth-api:v1    -f Services/Auth/Auth.Api/Dockerfile .
```

Docker Desktop Kubernetes бачить локально зібрані образи, тому в Deployment стоїть `imagePullPolicy: IfNotPresent` — без публікації в реєстр.

## 2. Secrets (поза репозиторієм)

Значення — зі змінних оточення (PowerShell). Ключ JWT має збігатися в Gateway, catalog-api й auth-api (Лаб. 09). Для локального кластера його можна взяти з параметра AppHost `jwt-secret`: `dotnet user-secrets list --project Platform.AppHost`.

```powershell
$SQL_PASSWORD = "<надійний пароль sa, ≥ 8 символів, великі/малі літери, цифри>"
$RABBIT_PASSWORD = "<пароль RabbitMQ>"
$JWT_SECRET = "<ключ підпису JWT з Лаб. 09, ≥ 32 символи>"
$ADMIN_PASSWORD = "<пароль admin@cinema.local>"

$CATALOG_DB = "Server=sql,1433;Database=CinemaCatalog;User Id=sa;Password=$SQL_PASSWORD;TrustServerCertificate=True"
$IDENTITY_DB = "Server=sql,1433;Database=IdentityDb;User Id=sa;Password=$SQL_PASSWORD;TrustServerCertificate=True"
$MESSAGING = "amqp://cinema:$RABBIT_PASSWORD@rabbitmq:5672"

kubectl create secret generic infra-secrets `
  --from-literal=MSSQL_SA_PASSWORD="$SQL_PASSWORD" `
  --from-literal=RABBITMQ_DEFAULT_PASS="$RABBIT_PASSWORD"

kubectl create secret generic catalog-secrets `
  --from-literal=ConnectionStrings__CatalogDb="$CATALOG_DB" `
  --from-literal=ConnectionStrings__redis="redis:6379" `
  --from-literal=ConnectionStrings__messaging="$MESSAGING" `
  --from-literal=Authentication__AuthService__SecretKey="$JWT_SECRET"

kubectl create secret generic auth-secrets `
  --from-literal=ConnectionStrings__IdentityDb="$IDENTITY_DB" `
  --from-literal=Authentication__AuthService__SecretKey="$JWT_SECRET" `
  --from-literal=Seed__AdminPassword="$ADMIN_PASSWORD"

kubectl create secret generic gateway-secrets `
  --from-literal=Authentication__AuthService__SecretKey="$JWT_SECRET"
```

> Дані Secret за замовчуванням лише закодовані Base64, не зашифровані: `kubectl get secret gateway-secrets -o yaml` показує значення, яке декодується. У production — шифрування etcd і зовнішні сховища (Vault, Azure Key Vault).

## 3. Розгортання

```powershell
kubectl config use-context docker-desktop
kubectl apply -f deploy/k8s/configmap.yaml
kubectl apply -f deploy/k8s/infrastructure-deployment.yaml -f deploy/k8s/infrastructure-service.yaml
kubectl apply -f deploy/k8s/auth-api-deployment.yaml -f deploy/k8s/auth-api-service.yaml
kubectl apply -f deploy/k8s/catalog-api-deployment.yaml -f deploy/k8s/catalog-api-service.yaml
kubectl apply -f deploy/k8s/gateway-deployment.yaml -f deploy/k8s/gateway-service.yaml
kubectl get pods,services
kubectl describe pod -l app=catalog-api      # події, стан liveness / readiness
```

## 4. Перевірка: Gateway → catalog-api через DNS Kubernetes

```powershell
kubectl port-forward service/gateway 8080:80
# в іншому терміналі:
$token = (Invoke-RestMethod -Method Post http://localhost:8080/auth/login -ContentType application/json `
          -Body (@{ login = "admin@cinema.local"; password = $ADMIN_PASSWORD } | ConvertTo-Json)).accessToken
Invoke-RestMethod http://localhost:8080/api/movies -Headers @{ Authorization = "Bearer $token" }
kubectl logs deploy/gateway | Select-String catalog
```

Gateway звертається до `http://catalog-api` — ім'я з ConfigMap (`services__catalog-api__http__0`). Вбудований DNS Kubernetes перетворює його на адресу Service у тому самому namespace. Код Gateway не змінювався: той самий формат адрес Aspire передавав для service discovery (Лаб. 05).

## 5. Демонстрації

```powershell
# Відновлення пода: Deployment одразу створює новий
kubectl delete pod -l app=catalog-api --wait=false; kubectl get pods -l app=catalog-api -w

# Readiness при недоступній БД: поди лишаються Running, але стають NotReady (0/1) і не отримують трафіку; liveness їх НЕ перезапускає
kubectl scale deploy/sql --replicas=0
kubectl get pods -l app=catalog-api -w
kubectl scale deploy/sql --replicas=1

# ConfigMap: нове значення контейнер бачить лише після перезапуску подів
kubectl edit configmap gateway-config
kubectl rollout restart deploy/gateway
```

## 6. Прибирання

```powershell
kubectl delete -f deploy/k8s/          # разом із PVC sql-data (бази видаляються)
kubectl delete secret infra-secrets catalog-secrets auth-secrets gateway-secrets
```
