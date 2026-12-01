import test from 'node:test';
import assert from 'node:assert/strict';
import { moverFocoConFlechas } from '../src/utils/keyboardNavigation.js';

function control(name) {
  return {
    name,
    hidden: false,
    getAttribute: () => null,
    getClientRects: () => [{ width: 12 }],
    closest: () => null,
    contains: () => false,
    focus() { this.doc.activeElement = this; }
  };
}
function fixture() {
  const categoryA = control('Categoría A');
  const categoryB = control('Categoría B');
  const productA = control('Producto A');
  const productB = control('Producto B');
  const cartClose = control('Cerrar carrito');
  const cartQuantity = control('Cantidad');
  const cartConfirm = control('Confirmar');
  const menu = [categoryA, categoryB];
  const products = [productA, productB];
  const cart = [cartClose, cartQuantity, cartConfirm];
  const drawer = { querySelectorAll: selector => selector.includes('category') ? menu : selector.includes('product') ? products : cart };
  const main = { querySelectorAll: selector => selector.includes('category') ? menu : selector.includes('product') ? products : cart };
  const documentRef = {
    activeElement: categoryA,
    querySelector: selector => selector === 'main' ? main : null,
    querySelectorAll: selector => selector === '[data-loy-dialog="true"]' ? [] : selector.includes('category') ? menu : products
  };
  for (const el of [...menu, ...products, ...cart]) el.doc = documentRef;
  const event = key => ({ key, ctrlKey: false, altKey: false, shiftKey: true, metaKey: false, target: documentRef.activeElement, prevented: false, preventDefault() { this.prevented = true; } });
  return { menu, products, cart, drawer, main, documentRef, event };
}
test('Shift+flecha avanza y retrocede por categorías sin carrito', () => {
  const t = fixture();
  assert.equal(moverFocoConFlechas(t.event('ArrowRight'), { documentRef: t.documentRef }), true);
  assert.equal(t.documentRef.activeElement, t.menu[1]);
  assert.equal(moverFocoConFlechas(t.event('ArrowLeft'), { documentRef: t.documentRef }), true);
  assert.equal(t.documentRef.activeElement, t.menu[0]);
});
test('Al abrir el carrito, Shift+flecha solo enfoca controles internos', () => {
  const t = fixture();
  const base = t.documentRef.querySelectorAll;
  t.documentRef.querySelectorAll = selector => selector.includes('data-loy-dialog') ? [t.drawer] : base(selector);
  assert.equal(moverFocoConFlechas(t.event('ArrowDown'), { drawerOpen: true, documentRef: t.documentRef }), true);
  assert.equal(t.documentRef.activeElement, t.cart[0]);
  assert.equal(moverFocoConFlechas(t.event('ArrowUp'), { drawerOpen: true, documentRef: t.documentRef }), true);
  assert.equal(t.documentRef.activeElement, t.cart[2]);
});
test('Un modal sobre el carrito tiene prioridad y no enfoca controles del fondo', () => {
  const t = fixture();
  const child = { querySelectorAll: () => [] };
  const original = t.documentRef.querySelectorAll;
  t.documentRef.querySelectorAll = selector => selector.includes('data-loy-dialog') ? [t.drawer, child] : original(selector);
  const ev = t.event('ArrowDown');
  assert.equal(moverFocoConFlechas(ev, { drawerOpen: true, documentRef: t.documentRef }), false);
  assert.equal(ev.prevented, false);
});
test('El atajo no interrumpe la edición de un campo de texto', () => {
  const t = fixture();
  const ev = t.event('ArrowLeft');
  ev.target = { closest: () => ({ tagName: 'INPUT' }) };
  assert.equal(moverFocoConFlechas(ev, { drawerOpen: true, documentRef: t.documentRef }), false);
});

test('Shift+flechas funciona en controles de administrador y operador', () => {
  for (const rol of ['ADMINISTRADOR', 'OPERADOR']) {
    const t = fixture();
    t.main.querySelectorAll = () => t.cart;
    t.documentRef.activeElement = t.cart[0];
    assert.equal(moverFocoConFlechas(t.event('ArrowDown'), { documentRef: t.documentRef }), true, rol);
    assert.equal(t.documentRef.activeElement, t.cart[1], rol);
    assert.equal(moverFocoConFlechas(t.event('ArrowUp'), { documentRef: t.documentRef }), true, rol);
    assert.equal(t.documentRef.activeElement, t.cart[0], rol);
  }
});
test('Ctrl+flechas no se captura y Shift+flechas dentro del diálogo no llega al menú', () => {
  const t = fixture();
  const ctrl = t.event('ArrowRight'); ctrl.shiftKey = false; ctrl.ctrlKey = true;
  assert.equal(moverFocoConFlechas(ctrl, { documentRef:t.documentRef }), false);
  const parent = t.documentRef.querySelectorAll;
  t.documentRef.querySelectorAll = selector => selector.includes('data-loy-dialog') ? [t.drawer] : parent(selector);
  t.documentRef.activeElement = t.menu[0];
  assert.equal(moverFocoConFlechas(t.event('ArrowRight'), { documentRef:t.documentRef }), true);
  assert.equal(t.documentRef.activeElement, t.cart[0]);
});


test('Alt+flechas no se captura; Shift+Tab conserva su comportamiento', () => {
  const t = fixture();
  const alt = t.event('ArrowRight'); alt.shiftKey = false; alt.altKey = true;
  assert.equal(moverFocoConFlechas(alt, { documentRef: t.documentRef }), false);
  assert.equal(alt.prevented, false);
  const tab = t.event('Tab');
  assert.equal(moverFocoConFlechas(tab, { documentRef: t.documentRef }), false);
  assert.equal(tab.prevented, false);
});

test('Shift+flechas evita selección de texto únicamente al mover el foco', () => {
  const t = fixture();
  const event = t.event('ArrowRight');
  assert.equal(moverFocoConFlechas(event, { documentRef: t.documentRef }), true);
  assert.equal(event.prevented, true);
  const editing = t.event('ArrowRight');
  editing.target = { closest: () => ({ tagName: 'TEXTAREA' }) };
  assert.equal(moverFocoConFlechas(editing, { documentRef: t.documentRef }), false);
  assert.equal(editing.prevented, false);
});
