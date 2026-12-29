-- 张澜耀 / 2410540810
-- 在 master 的 MySQL 中执行（mysql -u root -p < 07_mysql_create_table.sql）。
CREATE DATABASE IF NOT EXISTS weather
  DEFAULT CHARACTER SET utf8mb4
  COLLATE utf8mb4_general_ci;
USE weather;

DROP TABLE IF EXISTS temperature;
CREATE TABLE temperature (
  Tem_Date VARCHAR(10) NOT NULL,
  Tem_Max  DOUBLE DEFAULT NULL,
  Tem_Min  DOUBLE DEFAULT NULL,
  Tem_Avg  DOUBLE DEFAULT NULL,
  PRIMARY KEY (Tem_Date)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

SHOW CREATE TABLE temperature;
DESC temperature;
