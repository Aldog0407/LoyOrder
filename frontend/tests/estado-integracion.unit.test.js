import test from 'node:test';
import assert from 'node:assert/strict';
import { initialize, reducer, STORAGE_KEY } from '../src/state/storeLogic.js';
import { crearItemCarrito, CANTIDAD_MAXIMA } from '../src/utils/carrito.js';
import { revisarLineasConCatalogo } from '../src/utils/catalogoStock.js';

const producto = { id: 7, nombre: 'Torta', imagenUrl: null, agotado: false,
  variantes: [{ id: 70, nombre: 'Regular', precio: 62.5, agotado: false }] };
const item = (n = 1) => crearItemCarrito(producto, producto.variantes[0], n);
const storage = value => ({ getItem(key) { assert.equal(key, STORAGE_KEY); return JSON.stringify(value); } });

test('inicialización conserva carrito nuevo, ignora líneas antiguas y restaura coordenadas válidas', () => {
  const result = initialize(storage({ cart: [item(2), { dishId: 5, price: 20, quantity: 1 }],
    address: 'Calle 12, Centro', pin: { lng: -96.9, lat: 19.5 }, drawerOpen: true }));
  assert.equal(result.cart.length, 1);
  assert.equal(result.cart[0].variantId, 70);
  assert.equal(result.drawerOpen, false);
  assert.deepEqual(result.pin, { lng: -96.9, lat: 19.5 });
});

test('restauración ignora JSON inválido y pin porcentual sin lanzar excepción', () => {
  assert.deepEqual(initialize({ getItem: () => '{mal json' }).cart, []);
  const s = initialize(storage({ pin: { x: 50, y: 40 }, address: 'Centro Xalapa' }));
  assert.equal(s.address, '');
  assert.equal(s.pin, null);
});

test('agregar, aumentar, reducir y eliminar se mantienen inmutables', () => {
  const original = initialize(storage({}));
  const a = reducer(original, { type: 'ADD_ITEM', item: item(2) });
  const b = reducer(a, { type: 'ADD_ITEM', item: item(3) });
  const c = reducer(b, { type: 'CHANGE_QUANTITY', index: 0, delta: -4 });
  const d = reducer(c, { type: 'REMOVE_ITEM', index: 0 });
  assert.equal(a.cart[0].quantity, 2);
  assert.equal(b.cart[0].quantity, 5);
  assert.equal(c.cart[0].quantity, 1);
  assert.deepEqual(d.cart, []);
  assert.deepEqual(original.cart, []);
});

test('límite de carrito y acciones inválidas no permiten superar máximo', () => {
  const original = reducer(initialize(storage({})), { type: 'ADD_ITEM', item: item(CANTIDAD_MAXIMA) });
  const overflow = reducer(original, { type: 'ADD_ITEM', item: item(1) });
  assert.equal(overflow.cart[0].quantity, CANTIDAD_MAXIMA);
  assert.equal(overflow.toast.error, true);
  assert.equal(reducer(original, { type: 'ADD_ITEM', item: { dishId: 1 } }), original);
});

test('no reordena productos agotados ni variantes históricas inválidas', () => {
  const actual = { categorias: [{ productos: [producto] }] };
  const agotado = { categorias: [{ productos: [{ ...producto, agotado: true }] }] };
  assert.equal(revisarLineasConCatalogo([item()], actual).disponibles.length, 1);
  assert.equal(revisarLineasConCatalogo([item()], agotado).disponibles.length, 0);
  assert.equal(revisarLineasConCatalogo([{ ...item(), variantId: undefined }], actual).disponibles.length, 0);
});

test('repetir pedido agrega solamente líneas verificadas y deja carrito anterior intacto', () => {
  const initial = reducer(initialize(storage({})), { type: 'ADD_ITEM', item: item() });
  const verified = revisarLineasConCatalogo([item(2)], { categorias: [{ productos: [producto] }] }, initial.cart);
  const next = reducer(initial, { type: 'REORDER', items: verified.disponibles });
  assert.equal(next.cart[0].quantity, 3);
  assert.equal(initial.cart[0].quantity, 1);
  assert.equal(next.drawerOpen, true);
});

test('datos locales no sobreviven a CLEAR_SESSION_DATA y persisten como JSON serializable', () => {
  let state = reducer(initialize(storage({})), { type: 'ADD_ITEM', item: item() });
  state = reducer(state, { type: 'SET_ADDRESS', address: 'Calle Reforma 100', pin: { lng: -96.9, lat: 19.5 } });
  const restored = initialize(storage(JSON.parse(JSON.stringify(state))));
  assert.equal(restored.cart.length, 1);
  const clear = reducer(restored, { type: 'CLEAR_SESSION_DATA' });
  assert.equal(clear.cart.length, 0);
  assert.equal(clear.pin, null);
});
