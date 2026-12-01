import test from 'node:test';
import assert from 'node:assert/strict';
import { normalizarDashboard, estadoDashboard } from '../src/utils/dashboardModel.js';
import { prepararConfiguracionAdmin } from '../src/utils/configuracionAdmin.js';
import { isOpen, shippingFee, validateConfig } from '../src/utils/restaurant.js';
import { defaultConfig } from '../src/config/defaults.js';

const dashboard = () => ({ ventasDia: 1800.50, pedidosPendientes: 3, pedidosEntregados: 12,
  productosMasVendidos: [{ idVariante: 10, producto: 'Tacos', variante: null, unidades: 9, importe: 450 }] });
const config = () => ({ apertura: '09:00', cierre: '22:00', costoEnvio: '35.50',
  permiteDomicilio: true, permiteRecoleccion: true,
  metodosPago: [{ id: 7, nombre: 'Efectivo', activo: true, vinculado: true },
    { id: 9, nombre: 'Tarjeta', activo: true, vinculado: false }] });

test('dashboard conserva métricas reales y productos vendidos con variante opcional', () => {
  const value = normalizarDashboard(dashboard());
  assert.equal(value.ventasDia, 1800.5);
  assert.equal(value.productosMasVendidos[0].variante, '');
  assert.equal(estadoDashboard({ datos: value }), 'con-ventas');
});

test('dashboard distingue carga, error, falta de datos y ventas en cero', () => {
  assert.equal(estadoDashboard({ cargando: true }), 'cargando');
  assert.equal(estadoDashboard({ error: '503' }), 'error');
  assert.equal(estadoDashboard({}), 'sin-datos');
  assert.equal(estadoDashboard({ datos: normalizarDashboard({ ...dashboard(), ventasDia: 0, pedidosPendientes: 0, pedidosEntregados: 0, productosMasVendidos: [] }) }), 'sin-ventas');
});

test('dashboard rechaza importes, conteos y productos malformados en lugar de inventar cifras', () => {
  for (const data of [{ ...dashboard(), ventasDia: NaN }, { ...dashboard(), pedidosPendientes: -1 },
    { ...dashboard(), pedidosEntregados: 1.5 }, { ...dashboard(), productosMasVendidos: null },
    { ...dashboard(), productosMasVendidos: [{ idVariante: 1, producto: 'X', unidades: -2, importe: 4 }] }]) {
    assert.throws(() => normalizarDashboard(data));
  }
});

test('configuración envía solo IDs internos de métodos vinculados a Loyverse', () => {
  assert.deepEqual(prepararConfiguracionAdmin(config()), {
    apertura: '09:00', cierre: '22:00', costoEnvio: 35.5,
    permiteDomicilio: true, permiteRecoleccion: true, metodosActivos: [7]
  });
});

test('configuración rechaza modalidades deshabilitadas, horas inválidas, tarifa y pagos no vinculados', () => {
  for (const change of [
    { apertura: '25:00' }, { cierre: '09:00' }, { costoEnvio: -2 }, { costoEnvio: '' },
    { permiteDomicilio: false, permiteRecoleccion: false },
    { metodosPago: [{ id: 9, activo: true, vinculado: false }] },
    { metodosPago: [{ id: 7, activo: true, vinculado: true }, { id: 7, activo: true, vinculado: true }] },
  ]) assert.throws(() => prepararConfiguracionAdmin({ ...config(), ...change }));
});

test('horario nocturno y envío por kilómetros tienen límites claros', () => {
  const cfg = { ...defaultConfig, openingTime: '20:00', closingTime: '03:00', shipping: { mode: 'distance', base: 25, radiusKm: 3, perKm: 6 } };
  assert.equal(isOpen(cfg, new Date(2026, 10, 30, 2, 0)), true);
  assert.equal(isOpen(cfg, new Date(2026, 10, 30, 4, 0)), false);
  assert.equal(shippingFee(cfg, 'local', 99), 0);
  assert.equal(shippingFee(cfg, 'domicilio', 5), 37);
  assert.equal(validateConfig({ ...cfg, openingTime: '20:00', closingTime: '20:00' }) !== null, true);
});
