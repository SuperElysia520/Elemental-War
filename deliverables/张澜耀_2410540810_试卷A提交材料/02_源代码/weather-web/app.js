/*
 * 2023 daily temperature dashboard — 张澜耀 / 2410540810
 * The JSON payload intentionally stores raw tenths of °C. Conversion to Celsius
 * happens here, at the rendering boundary; no temperature is converted in Java.
 */
(function () {
  'use strict';

  var chartElement = document.getElementById('temperatureChart');
  var statusElement = document.getElementById('chartStatus');
  var chart = echarts.init(chartElement, null, { renderer: 'canvas' });

  function showStatus(message, isError) {
    statusElement.textContent = message;
    statusElement.classList.add('is-visible');
    if (isError) {
      statusElement.classList.add('is-error');
    }
  }

  function fullDate(shortDate) {
    var parts = shortDate.split('-');
    return parts[0] + '年' + Number(parts[1]) + '月' + Number(parts[2]) + '日';
  }

  function expandMonthDay(monthDay) {
    var parts = monthDay.split('/');
    return '2023-' + parts[0] + '-' + parts[1];
  }

  function setMetric(id, text) {
    document.getElementById(id).textContent = text;
  }

  fetch('data.json', { cache: 'no-store' })
    .then(function (response) {
      if (!response.ok) {
        throw new Error('HTTP ' + response.status);
      }
      return response.json();
    })
    .then(function (payload) {
      if (!payload || !Array.isArray(payload.temperature) || payload.temperature.length !== 365) {
        throw new Error('数据文件格式异常或天数不等于 365');
      }

      var rows = payload.temperature;
      var rawToCelsius = function (raw) { return raw / 10; };
      // MySQL / JSON use MM/DD.  The year is added only for display and for
      // selecting a deterministic tooltip through the URL hash.
      var dates = rows.map(function (row) { return expandMonthDay(row.Tem_Date); });
      var maxTemperatures = rows.map(function (row) { return rawToCelsius(row.Tem_Max); });
      var minTemperatures = rows.map(function (row) { return rawToCelsius(row.Tem_Min); });
      var avgTemperatures = rows.map(function (row) { return rawToCelsius(row.Tem_Avg); });

      var annualMean = avgTemperatures.reduce(function (sum, t) { return sum + t; }, 0) / rows.length;
      var annualMaximum = Math.max.apply(null, maxTemperatures);
      var annualMinimum = Math.min.apply(null, minTemperatures);
      var warmestMaximumIndex = maxTemperatures.indexOf(annualMaximum);
      var coldestMinimumIndex = minTemperatures.indexOf(annualMinimum);
      // Align the headline count with the exam's Hive query: the displayed
      // annual mean is rounded to one decimal and then used as the threshold.
      var roundedAnnualMean = Number(annualMean.toFixed(1));
      var daysAbove = avgTemperatures.filter(function (t) { return t > roundedAnnualMean; }).length;

      setMetric('annualMean', annualMean.toFixed(1));
      setMetric('annualMax', annualMaximum.toFixed(1));
      setMetric('annualMin', annualMinimum.toFixed(1));
      setMetric('daysAbove', String(daysAbove));
      setMetric('maxDate', fullDate(dates[warmestMaximumIndex]) + ' 达到全年最高');
      setMetric('minDate', fullDate(dates[coldestMinimumIndex]) + ' 达到全年最低');

      var colors = { avg: '#c54138', max: '#213f5d', min: '#26919b' };
      var axisText = '#667d90';
      var splitLine = '#e9eef2';

      chart.setOption({
        animationDuration: 650,
        animationDurationUpdate: 300,
        textStyle: { fontFamily: '"Microsoft YaHei", "Segoe UI", Arial, sans-serif' },
        color: [colors.avg, colors.max, colors.min],
        aria: { enabled: true },
        legend: {
          top: 15,
          right: 20,
          itemWidth: 23,
          itemHeight: 3,
          itemGap: 28,
          icon: 'path://M0,0 L23,0 L23,3 L0,3 Z',
          selectedMode: true,
          textStyle: { color: '#465f73', fontSize: 13, padding: [0, 0, 0, 4] },
          data: ['平均温度', '最高温度', '最低温度']
        },
        grid: { left: 72, right: 36, top: 76, bottom: 92, containLabel: false },
        tooltip: {
          trigger: 'axis',
          confine: true,
          backgroundColor: 'rgba(20, 40, 59, 0.94)',
          borderColor: 'rgba(20, 40, 59, 0.94)',
          borderWidth: 0,
          padding: [12, 15],
          textStyle: { color: '#ffffff', fontSize: 13 },
          extraCssText: 'border-radius:9px;box-shadow:0 9px 26px rgba(17,38,57,.22);',
          axisPointer: { type: 'line', lineStyle: { color: '#8ea4b4', width: 1, type: 'dashed' } },
          formatter: function (params) {
            if (!params || !params.length) { return ''; }
            var index = params[0].dataIndex;
            var lines = ['<div style="font-weight:600;margin-bottom:7px;letter-spacing:.04em">' + fullDate(dates[index]) + '</div>'];
            params.forEach(function (param) {
              lines.push(
                '<div style="display:flex;align-items:center;min-width:182px;line-height:23px">' +
                '<span style="width:7px;height:7px;border-radius:50%;display:inline-block;margin-right:8px;background:' + param.color + '"></span>' +
                '<span style="flex:1;color:#d6e0e8">' + param.seriesName + '</span>' +
                '<span style="font-weight:600;font-variant-numeric:tabular-nums">' + Number(param.value).toFixed(1) + ' ℃</span></div>'
              );
            });
            return lines.join('');
          }
        },
        xAxis: {
          type: 'category',
          boundaryGap: false,
          data: dates,
          axisLine: { lineStyle: { color: '#cbd7e0', width: 1 } },
          axisTick: { show: false },
          axisLabel: {
            color: axisText,
            fontSize: 11.5,
            margin: 16,
            interval: function (index, value) { return value.slice(-3) === '-01'; },
            formatter: function (value) { return value.slice(5).replace('-', '/'); }
          },
          splitLine: { show: false }
        },
        yAxis: {
          type: 'value',
          name: '气温（℃）',
          nameTextStyle: { color: '#5d7588', fontSize: 12.5, padding: [0, 0, 12, 0] },
          axisLine: { show: false },
          axisTick: { show: false },
          axisLabel: { color: axisText, fontSize: 12, margin: 12, formatter: '{value}°' },
          splitLine: { lineStyle: { color: splitLine, width: 1 } }
        },
        dataZoom: [
          { type: 'inside', xAxisIndex: 0, filterMode: 'none', start: 0, end: 100, zoomOnMouseWheel: true },
          {
            type: 'slider', xAxisIndex: 0, filterMode: 'none', start: 0, end: 100,
            height: 20, bottom: 28, left: 72, right: 36,
            backgroundColor: '#f4f7f9', borderColor: '#edf2f5', fillerColor: 'rgba(50,148,158,.14)',
            showDetail: false, brushSelect: false, handleSize: 16,
            handleStyle: { color: '#ffffff', borderColor: '#7aa9b2', borderWidth: 1.5, shadowBlur: 4, shadowColor: 'rgba(30,70,90,.18)' },
            moveHandleSize: 0,
            dataBackground: { lineStyle: { color: '#a8c4cd', width: 1 }, areaStyle: { color: '#dbe8ec', opacity: .48 } },
            selectedDataBackground: { lineStyle: { color: '#4f9fa8' }, areaStyle: { color: '#a8d0d5', opacity: .26 } }
          }
        ],
        toolbox: {
          show: true, right: 27, top: 45, itemSize: 14, iconStyle: { borderColor: '#8296a5' },
          feature: {
            dataZoom: { yAxisIndex: 'none', title: { zoom: '区域缩放', back: '还原缩放' } },
            restore: { title: '恢复原始视图' },
            saveAsImage: { title: '保存为图片', backgroundColor: '#ffffff', pixelRatio: 2 }
          }
        },
        series: [
          {
            name: '平均温度', type: 'line', data: avgTemperatures,
            showSymbol: false, symbol: 'circle', symbolSize: 6,
            lineStyle: { color: colors.avg, width: 2.35, opacity: 0.97 },
            itemStyle: { color: colors.avg },
            emphasis: { focus: 'series', lineStyle: { width: 2.6 } },
            markLine: {
              silent: true, symbol: ['none', 'none'],
              lineStyle: { color: '#bb655e', width: 1.15, type: 'dashed', opacity: 0.78 },
              label: {
                show: true, position: 'insideEndTop', formatter: '年均 ' + annualMean.toFixed(1) + ' ℃',
                color: '#a63d35', fontSize: 11.5, backgroundColor: 'rgba(255,255,255,.82)', padding: [2, 5]
              },
              data: [{ yAxis: annualMean }]
            }
          },
          {
            name: '最高温度', type: 'line', data: maxTemperatures,
            showSymbol: false, symbol: 'circle', symbolSize: 6,
            lineStyle: { color: colors.max, width: 2.1, opacity: 0.98 },
            itemStyle: { color: colors.max }, emphasis: { focus: 'series', lineStyle: { width: 2.4 } }
          },
          {
            name: '最低温度', type: 'line', data: minTemperatures,
            showSymbol: false, symbol: 'circle', symbolSize: 6,
            lineStyle: { color: colors.min, width: 2.1, opacity: 0.98 },
            itemStyle: { color: colors.min }, emphasis: { focus: 'series', lineStyle: { width: 2.4 } }
          }
        ]
      }, true);

      chartElement.setAttribute('aria-label',
        '2023年逐日气温折线图：年均温' + annualMean.toFixed(1) + '摄氏度，最高' + annualMaximum.toFixed(1) +
        '摄氏度，最低' + annualMinimum.toFixed(1) + '摄氏度，高于年均温' + daysAbove + '天。');
      statusElement.style.display = 'none';

      // A deterministic tooltip state is useful for documentation screenshots.
      function showRequestedTip() {
        var match = /(?:^|[#&])tip=(\d{4}-\d{2}-\d{2})/.exec(window.location.hash);
        if (!match) { return; }
        var index = dates.indexOf(match[1]);
        if (index >= 0) {
          chart.dispatchAction({ type: 'showTip', seriesIndex: 0, dataIndex: index });
        }
      }
      showRequestedTip();
      window.addEventListener('hashchange', function () {
        chart.dispatchAction({ type: 'hideTip' });
        showRequestedTip();
      });
    })
    .catch(function (error) {
      showStatus('数据加载失败：' + error.message + '。请通过 HTTP 服务访问本页面，例如运行 start_web.bat。', true);
    });

  window.addEventListener('resize', function () { chart.resize(); });
})();
