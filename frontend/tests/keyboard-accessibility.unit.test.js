import test from 'node:test';
import assert from 'node:assert/strict';
import { tipoToast } from '../src/utils/notification.js';
import { moverFocoConFlechas } from '../src/utils/keyboardNavigation.js';

test('toasts tienen texto e icono PNG para los cuatro niveles', () => {
  for (const [variant, icono, texto] of [['success', 'success', 'Listo'], ['error', 'pending', 'Error'], ['warning', 'pending', 'Atención'], ['info', 'menu', 'Información']]) {
    assert.deepEqual({icono:tipoToast({variant}).icono,texto:tipoToast({variant}).texto}, {icono,texto});
  }
});
test('sin diálogo ni contenido enfocable no intercepta el navegador', () => {
  const event = {key:'ArrowLeft',altKey:false,ctrlKey:false,shiftKey:true,metaKey:false,preventDefault(){throw Error('No debió impedirse')}};
  const documentRef={querySelectorAll(){return []},querySelector(){return null}};
  assert.equal(moverFocoConFlechas(event,{documentRef}),false);
});
