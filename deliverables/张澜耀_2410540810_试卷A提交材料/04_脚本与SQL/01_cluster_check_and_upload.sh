#!/usr/bin/env bash
# 上传合并后的 data.txt 并核对 HDFS 副本。张澜耀 / 2410540810
# 用法: ./01_cluster_check_and_upload.sh /root/weather_case/data.txt
set -Eeuo pipefail

LOCAL_DATA="${1:-/root/weather_case/data.txt}"
HADOOP_HOME="${HADOOP_HOME:-/usr/local/hadoop}"
export PATH="$HADOOP_HOME/bin:$PATH"

test -s "$LOCAL_DATA" || { echo "找不到非空输入文件: $LOCAL_DATA"; exit 1; }

echo "========== master / slave1 / slave2 进程 =========="
for host in ${CLUSTER_HOSTS:-master slave1 slave2}; do
  echo "----- $host -----"
  ssh "$host" "hostname; jps"
done

echo "========== HDFS 健康状态 =========="
hdfs dfsadmin -report | grep -E "Name:|Live datanodes|Configured Capacity|DFS Used%|Under replicated blocks" || true

echo "========== 创建目录并上传 =========="
hdfs dfs -mkdir -p /usr/hadoop/in
hdfs dfs -put -f "$LOCAL_DATA" /usr/hadoop/in/data.txt

echo "========== 输入验证 =========="
hdfs dfs -ls -h /usr/hadoop/in
hdfs dfs -du -h /usr/hadoop/in/data.txt
hdfs dfs -cat /usr/hadoop/in/data.txt | wc -l
# 本地数据与远端的 SHA-256 应一致；避免把只上传一部分的文件当成成功。
sha256sum "$LOCAL_DATA"
hdfs dfs -cat /usr/hadoop/in/data.txt | sha256sum
