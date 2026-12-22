// Consulta o pedido até o pagamento ser confirmado e então mostra a chave.
(() => {
  const caixa = document.getElementById('pedido');
  if (!caixa) return;

  const token = caixa.dataset.token;
  const estados = ['pendente', 'pago', 'cancelado'];
  const erro = document.getElementById('estado-erro');
  let tentativas = 0;

  function mostrar(estado) {
    for (const nome of estados) {
      document.getElementById('estado-' + nome).hidden = nome !== estado;
    }
  }

  async function consultar() {
    tentativas++;
    try {
      const resposta = await fetch('api/pedido.php?token=' + encodeURIComponent(token), { cache: 'no-store' });
      if (!resposta.ok) throw new Error('HTTP ' + resposta.status);
      const pedido = await resposta.json();
      erro.hidden = true;

      if (pedido.status === 'pago' && pedido.chave) {
        document.getElementById('chave').textContent = pedido.chave;
        mostrar('pago');
        return;
      }
      if (pedido.status === 'reembolsado' || pedido.status === 'estornado') {
        mostrar('cancelado');
        return;
      }
    } catch (e) {
      erro.hidden = false;
    }
    // Rápido no começo (Pix), depois mais espaçado.
    setTimeout(consultar, tentativas < 40 ? 3000 : 15000);
  }

  document.getElementById('copiar').addEventListener('click', async (evento) => {
    const botao = evento.currentTarget;
    try {
      await navigator.clipboard.writeText(document.getElementById('chave').textContent);
      botao.textContent = 'Copiada';
    } catch {
      botao.textContent = 'Selecione e copie';
    }
    setTimeout(() => (botao.textContent = 'Copiar'), 2500);
  });

  consultar();
})();
