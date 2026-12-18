import React, { useEffect, useRef } from 'react';
import * as echarts from 'echarts';
import type { EChartsOption } from 'echarts';

/** ECharts 包装。自动随容器尺寸变化，暗色主题。 */
export function EChart({
  option,
  height = 260,
  className = '',
}: {
  option: EChartsOption;
  height?: number;
  className?: string;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const chartRef = useRef<echarts.ECharts | null>(null);

  useEffect(() => {
    if (!ref.current) return;
    const chart = echarts.init(ref.current, undefined, { renderer: 'canvas' });
    chartRef.current = chart;
    const ro = new ResizeObserver(() => chart.resize());
    ro.observe(ref.current);
    return () => {
      ro.disconnect();
      chart.dispose();
      chartRef.current = null;
    };
  }, []);

  useEffect(() => {
    chartRef.current?.setOption(option, { notMerge: true });
  }, [option]);

  return <div ref={ref} className={`chart ${className}`} style={{ height }} />;
}

/** 暗色图表基础配置。 */
export const CHART_BASE: EChartsOption = {
  backgroundColor: 'transparent',
  textStyle: {
    color: '#a9b6c7',
    fontFamily:
      "-apple-system, BlinkMacSystemFont, 'Segoe UI', 'Microsoft YaHei', 'PingFang SC', sans-serif",
    fontSize: 12,
  },
  grid: { left: 52, right: 18, top: 30, bottom: 34, containLabel: false },
  tooltip: {
    backgroundColor: '#171e29',
    borderColor: '#2f3b4d',
    textStyle: { color: '#e6edf5', fontSize: 12 },
    axisPointer: { lineStyle: { color: '#3d4b60' }, crossStyle: { color: '#3d4b60' } },
  },
  legend: {
    textStyle: { color: '#a9b6c7', fontSize: 11 },
    itemWidth: 12,
    itemHeight: 8,
    top: 2,
  },
};

export const AXIS_LINE = { lineStyle: { color: '#2f3b4d' } };
export const AXIS_LABEL = { color: '#7b8899', fontSize: 11 };
export const SPLIT_LINE = { lineStyle: { color: '#232d3c', type: 'dashed' as const } };

export const SCHOOL_COLOR = {
  returnEdge: '#7fd6cf',
  thunder: '#b89cff',
  lantern: '#f0a04b',
} as const;

export const SERIES_COLORS = ['#7fb4d9', '#7fd6cf', '#b89cff', '#f0a04b', '#6fbf8b', '#e06c6c', '#d9a441', '#9aa7b8'];
