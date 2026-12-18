/**
 * 持久化数据结构版本。
 *
 * 单独放在这里，避免数据层（src/data）反向依赖状态仓库（src/store），
 * 也让单元测试不必加载 IndexedDB 相关依赖。
 * store/useLab.ts 从这里导入并重新导出，保持既有调用点不变。
 */
export const SCHEMA_VERSION = 1;
