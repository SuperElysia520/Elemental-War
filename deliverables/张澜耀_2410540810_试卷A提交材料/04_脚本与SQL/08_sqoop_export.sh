#!/usr/bin/env bash
# 在 master 上把 MapReduce 结果经 Sqoop 导出到 MySQL。张澜耀 / 2410540810
set -Eeuo pipefail

SQOOP_HOME="${SQOOP_HOME:-/usr/local/sqoop-1.4.7.bin__hadoop-2.6.0}"
MYSQL_HOST="${MYSQL_HOST:-master}"
MYSQL_DATABASE="${MYSQL_DATABASE:-weather}"
MYSQL_USER="${MYSQL_USER:-root}"
# 不要把真实密码写入提交包。运行前在当前 shell 设置环境变量 MYSQL_PASSWORD。
: "${MYSQL_PASSWORD:?请先在当前终端设置 MYSQL_PASSWORD}"

"$SQOOP_HOME/bin/sqoop" export \
  --connect "jdbc:mysql://${MYSQL_HOST}:3306/${MYSQL_DATABASE}?useUnicode=true&characterEncoding=UTF-8&useSSL=false" \
  --username "$MYSQL_USER" \
  --password "$MYSQL_PASSWORD" \
  --table temperature \
  --export-dir /usr/hadoop/temperature \
  --input-fields-terminated-by '\t' \
  --num-mappers 1 \
  --batch

echo "Sqoop 退出码为 0；继续运行 09_mysql_verify.sql 验证行数与数值。"
