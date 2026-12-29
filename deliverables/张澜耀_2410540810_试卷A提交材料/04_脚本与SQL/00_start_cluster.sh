#!/usr/bin/env bash
# 在已配置 SSH 免密的 master 上执行。张澜耀 / 2410540810
set -Eeuo pipefail

HADOOP_HOME="${HADOOP_HOME:-/usr/local/hadoop}"
export HADOOP_HOME
export PATH="$HADOOP_HOME/bin:$HADOOP_HOME/sbin:$PATH"

echo "[1/3] 启动 HDFS"
"$HADOOP_HOME/sbin/start-dfs.sh"
echo "[2/3] 启动 YARN"
"$HADOOP_HOME/sbin/start-yarn.sh"
echo "[3/3] 等待守护进程监听端口"
sleep 5

# jps 只显示当前主机的 Java 进程；不要把在一台主机上执行的结果当作三台的结果。
for host in ${CLUSTER_HOSTS:-master slave1 slave2}; do
  echo "================ $host ================"
  ssh "$host" "hostname; jps"
done

echo "================ HDFS capacity ================"
hdfs dfsadmin -report | grep -E "Name:|Live datanodes|Configured Capacity|DFS Used%|Under replicated blocks" || true
echo "================ YARN nodes ================"
yarn node -list
