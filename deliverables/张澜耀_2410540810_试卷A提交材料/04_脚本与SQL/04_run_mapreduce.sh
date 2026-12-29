#!/usr/bin/env bash
# 在 Hadoop 2.6.5 三节点集群的 master 上提交并验收 MapReduce。
set -Eeuo pipefail
HADOOP_HOME="${HADOOP_HOME:-/usr/local/hadoop}"
export PATH="$HADOOP_HOME/bin:$PATH"
WORK_DIR="${WORK_DIR:-/root/weather_case}"
JAR="${JAR:-$WORK_DIR/temperature.jar}"
INPUT_URI="${INPUT_URI:-hdfs://master:8020/usr/hadoop/in}"
OUTPUT_URI="${OUTPUT_URI:-hdfs://master:8020/usr/hadoop/temperature}"

test -s "$JAR" || { echo "找不到 $JAR，请先运行 mvn clean package"; exit 1; }
if [[ -s "$WORK_DIR/data.txt" ]]; then
  echo "示例输入: $(head -n 2 "$WORK_DIR/data.txt" | tr '\t' ' ')"
fi

# 输出目录必须不存在。请先确认该路径是本次实验目录再清理历史输出。
if hdfs dfs -test -e "$OUTPUT_URI"; then
  hdfs dfs -rm -r "$OUTPUT_URI"
fi

# 无参数时 JobMain 使用题设默认输入/输出路径。
# 此处显式传入同一路径，便于在不同集群上替换 URI 后复用脚本。
hadoop jar "$JAR" cn.sky.hadoop.JobMain "$INPUT_URI" "$OUTPUT_URI" 2>&1 | tee "$WORK_DIR/mapreduce.log"

test "${PIPESTATUS[0]}" -eq 0
echo "========== 输出清单 =========="
hdfs dfs -ls -h "$OUTPUT_URI"
echo "========== 输出行数（应为 365） =========="
hdfs dfs -cat "$OUTPUT_URI/part-r-00000" | wc -l
echo "========== 前 8 行 / 后 5 行 =========="
hdfs dfs -cat "$OUTPUT_URI/part-r-00000" | head -n 8
hdfs dfs -cat "$OUTPUT_URI/part-r-00000" | tail -n 5
echo "========== 回取到本地 =========="
hdfs dfs -get -f "$OUTPUT_URI/part-r-00000" "$WORK_DIR/temperature_data"
hdfs dfs -get -f "$OUTPUT_URI/_SUCCESS" "$WORK_DIR/_SUCCESS"
ls -lh "$WORK_DIR/temperature_data"
