#!/usr/bin/env bash
# Checks what the web image's Nginx passes to the API in X-Forwarded-For and X-Forwarded-Proto
# (nginx/default.conf.template), against a stand-in API that echoes those headers back.
# Usage: test-forwarded-headers.sh <web image>. Needs Docker; runs in CI (pr.yml) and locally.
set -euo pipefail
image=$1
net=fh-$$
cleanup() { docker rm -f "$net-echo" "$net-untrusted" "$net-trusted" >/dev/null 2>&1 || true; docker network rm "$net" >/dev/null 2>&1 || true; }
trap cleanup EXIT
docker network create "$net" >/dev/null

# The stand-in API: the same base image as the web image, answering every request with the two headers.
docker run -d --name "$net-echo" --network "$net" --network-alias echo --entrypoint sh nginxinc/nginx-unprivileged:1.30-alpine -c \
  'printf "%s\n" "server { listen 8080; location / { default_type text/plain; return 200 \"for=\$http_x_forwarded_for proto=\$http_x_forwarded_proto\"; } }" > /etc/nginx/conf.d/default.conf && exec nginx -g "daemon off;"' >/dev/null

# The default (Docker Compose): no proxy trusted. Azure's setting: the ingress in front is trusted.
docker run -d --name "$net-untrusted" --network "$net" -e API_UPSTREAM=http://echo:8080 -p 127.0.0.1:18081:8080 "$image" >/dev/null
docker run -d --name "$net-trusted" --network "$net" -e API_UPSTREAM=http://echo:8080 -e TRUSTED_PROXY=0.0.0.0/0 -p 127.0.0.1:18082:8080 "$image" >/dev/null

fail=0
check() { # name, port, path, expected (exact), then curl header arguments
  local name=$1 port=$2 path=$3 expected=$4; shift 4
  # Retried on every error until Nginx is up and has written its config from the template.
  local got
  got=$(curl -fsS --retry 15 --retry-all-errors --retry-delay 1 "$@" "http://127.0.0.1:$port$path")
  if [[ "$got" == "$expected" ]]; then echo "ok   $name: $got"; else echo "FAIL $name: got '$got', expected '$expected'"; fail=1; fi
}

# The address the untrusted server sees is Docker's gateway; whatever the client sent must not appear.
gateway=$(docker network inspect "$net" -f '{{(index .IPAM.Config 0).Gateway}}')
for path in /api/x /api/hubs/x; do
  check "untrusted, client headers ignored ($path)" 18081 "$path" "for=$gateway proto=http" \
    -H "X-Forwarded-For: 192.0.2.66" -H "X-Forwarded-Proto: https"
  check "trusted, rightmost entry taken ($path)" 18082 "$path" "for=203.0.113.7 proto=https" \
    -H "X-Forwarded-For: 192.0.2.66, 203.0.113.7" -H "X-Forwarded-Proto: https"
done
exit $fail
