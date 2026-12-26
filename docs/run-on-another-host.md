# Run it on another host

One set of containers runs the whole assistant: the web pages, the API, PostgreSQL, the login server and the language models. The host only needs [Docker](https://docs.docker.com/engine/install/) with Compose, about 25 GB of disk space and 16 GB of memory. Why it works this way is in [ADR 20](adr/0020-one-set-of-containers.md).

## Start it

```bash
git clone https://github.com/gvh1993/dutch-gov-rag.git && cd dutch-gov-rag
cp .env.example .env   # and fill in the empty values
docker compose up --build --detach --wait
```

The first start builds the applications and downloads the models. Then import a law, here the Wet open overheid:

```bash
source .env
TOKEN=$(curl -s $LOGIN_ADDRESS/realms/dutch-gov-rag/protocol/openid-connect/token \
  -d grant_type=client_credentials -d client_id=local-tools -d client_secret=$LOCAL_TOOLS_SECRET | sed 's/.*"access_token":"\([^"]*\)".*/\1/')
curl -X PUT http://localhost:5080/laws/BWBR0045754 -H "Authorization: Bearer $TOKEN"
```

Open `WEB_ADDRESS` in a browser, by default `http://localhost:5090`, and log in as `jurist` with the `DEMO_USER_PASSWORD` that you chose.

The ports are the same as in development, so stop the AppHost first when it runs on the same machine.

## Let other people use it

Every port is only open on the host itself. To let others in, put a reverse proxy with HTTPS in front of two of them:

| Address in `.env` | Port |
| --- | --- |
| `WEB_ADDRESS`, such as `https://assistent.example.nl` | 5090 |
| `LOGIN_ADDRESS`, such as `https://login.example.nl` | 8180 |

The proxy must pass on the original `Host` header (in nginx: `proxy_set_header Host $host`). It must also set `X-Forwarded-For` and `X-Forwarded-Proto` itself, and not take them over from the visitor. Run `docker compose up --detach --wait` again after a change in `.env`. Only `POSTGRES_PASSWORD` cannot change this way: PostgreSQL uses it when it creates the database, so choose it before the first start.

## Update it

```bash
git pull
docker compose up --build --force-recreate --detach --wait
```

The API updates the database when it starts. `--force-recreate` makes the login server read its file again. Everyone has to log in again after an update.

## Back it up and move it

Everything that you cannot download again is in the database: the laws with their embeddings, the requests and their log. Stop the applications on the old host, so nobody records something that does not move with it, and make a back-up:

```bash
docker compose stop web api
docker compose exec -T postgres pg_dump --username postgres --format custom ragdb > backup.dump
```

The file can contain personal data, so treat it like the database itself. On the new host, make a new `.env`, and restore before the API makes its own tables:

```bash
docker compose up --detach --wait postgres
docker compose exec -T postgres pg_restore --username postgres --dbname ragdb --exit-on-error < backup.dump
docker compose up --build --detach --wait
```

The new host can have other passwords and another address. It needs the same embedding model, because embeddings of different models cannot be compared; `compose.yaml` takes care of that.

The [move test](../.github/workflows/move-test.yml) does this on GitHub with two new machines. It passes when search finds the same five articles for all twenty questions of the [evals](evals/README.md), and the model on the new host answers with a source. The order is not compared: another processor calculates a slightly different embedding of the question, and in the first run that made two articles that are almost as close change places.

## What it does not do

- **Real users.** The login server only has the two demo users. Connect the login service of your organisation instead: any OpenID Connect provider works ([ADR 9](adr/0009-login-with-openid-connect.md)).
- **Internal documents.** They can only be imported in development, for now ([ADR 10](adr/0010-access-per-document-in-the-query.md)).
- **A GPU.** The set uses the CPU, so an answer can take 40 seconds.
- **Automatic back-ups and monitoring.** You have to schedule `pg_dump` yourself; that works without stopping the applications. Write every back-up to a new file, because a command that fails leaves an empty one. A back-up also keeps requests that the application has deleted since, so do not keep it longer than needed.
