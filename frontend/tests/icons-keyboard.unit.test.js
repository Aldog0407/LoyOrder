import test from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { iconoMetodoPago } from '../src/utils/checkout.js';

const png = name => new URL(`../public/icons/flaticon/${name}.png`, import.meta.url);

test('los tres medios de pago usan PNG diferentes', () => {
  assert.equal(iconoMetodoPago('Efectivo'), 'cash');
  assert.equal(iconoMetodoPago('Tarjeta de crédito/débito'), 'card');
  assert.equal(iconoMetodoPago('Pagos digitales'), 'digital');
  for (const name of ['cash','card','digital']) assert.ok(existsSync(png(name)));
});

test('logo y carrito existen como PNG locales', () => {
  assert.ok(existsSync(png('logo')));
  assert.ok(existsSync(png('cart')));
});

test('componente gráfico preserva PNG y no utiliza máscaras SVG', () => {
  const icon = readFileSync(new URL('../src/components/UiIcon.jsx', import.meta.url), 'utf8');
  assert.match(icon, /<img/);
  assert.match(icon, /\.png/);
  assert.doesNotMatch(icon, /mask-image|\.svg/);
});
