#!/usr/bin/env bash
# 将 NOAA 2023 全年站点 gzip 按文件名排序拼接为制表/空白分隔文本。
# 默认实验范围：指导书 2023/5* 的 397 个归档（约 12.1 MB 压缩、73.1 MB 解压）。
# 若指定含全量 13359 个归档的目录，则解压后约 4.6 GB，需预留磁盘空间。
# 用法: bash 03_merge_2023.sh /root/weather_case/noaa_raw /root/weather_case/data.txt
set -Eeuo pipefail
export LC_ALL=C

RAW_DIR="${1:-/root/weather_case/data/ftp.ncdc.noaa.gov/pub/data/noaa/isd-lite/2023}"
MERGED="${2:-/root/weather_case/data.txt}"
[[ -d "$RAW_DIR" ]] || { echo "未找到原始数据目录: $RAW_DIR"; exit 1; }
mkdir -p "$(dirname "$MERGED")"

# 兼容 wget -r 的嵌套目录和下载脚本的平铺目录；只接受真正的 2023 站点归档。
mapfile -d '' -t files < <(find "$RAW_DIR" -type f -name '*-2023.gz' -print0 | sort -z)
(( ${#files[@]} > 0 )) || { echo "未找到 gzip 文件: $RAW_DIR"; exit 1; }
{
  for f in "${files[@]}"; do
    case "$(basename "$f")" in
      *-2023.gz) ;;
      *) echo "跳过不符合命名规则的文件: $f" >&2; exit 1 ;;
    esac
  done
}
printf 'gz_files=%d\n' "${#files[@]}"
started=$(date +%s)
gzip -dc "${files[@]}" > "$MERGED"
printf 'raw_bytes=%s elapsed_s=%s\n' "$(stat -c %s "$MERGED")" "$(( $(date +%s) - started ))"
printf 'physical_lines=%s\n' "$(wc -l < "$MERGED")"
sha256sum "$MERGED" | tee "${MERGED}.sha256"
