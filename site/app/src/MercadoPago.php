<?php
declare(strict_types=1);

/**
 * Cliente mínimo da API do Mercado Pago (Checkout Pro), só com cURL.
 * Sem Composer, para rodar em qualquer hospedagem compartilhada.
 */
final class MercadoPago
{
    /** Cria a preferência de pagamento e devolve ['id' => ..., 'init_point' => ...]. */
    public static function criarPreferencia(array $pedido): array
    {
        $paginaRetorno = url('obrigado.php?pedido=' . $pedido['token']);
        return self::requisitar('POST', '/checkout/preferences', [
            'items' => [[
                'id'          => 'gaveta-licenca',
                'title'       => cfg('produto_nome') . ' - licença para 1 PC',
                'quantity'    => 1,
                'currency_id' => 'BRL',
                'unit_price'  => $pedido['valor_centavos'] / 100,
            ]],
            'payer'              => ['email' => $pedido['email']],
            'external_reference' => $pedido['token'],
            'notification_url'   => url('api/webhook.php'),
            'back_urls'          => ['success' => $paginaRetorno, 'pending' => $paginaRetorno, 'failure' => $paginaRetorno],
            'auto_return'        => 'approved',
            'statement_descriptor' => strtoupper((string) cfg('produto_nome')),
        ]);
    }

    public static function buscarPagamento(string $id): array
    {
        return self::requisitar('GET', '/v1/payments/' . rawurlencode($id));
    }

    /**
     * Confere o header x-signature do webhook (HMAC-SHA256), como na documentação:
     * manifesto "id:{data.id};request-id:{x-request-id};ts:{ts};".
     */
    public static function assinaturaValida(string $xSignature, string $xRequestId, string $dataId, string $segredo): bool
    {
        if ($segredo === '' || $xSignature === '') {
            return false;
        }
        $partes = [];
        foreach (explode(',', $xSignature) as $parte) {
            [$k, $v] = array_pad(explode('=', trim($parte), 2), 2, '');
            $partes[$k] = $v;
        }
        if (empty($partes['ts']) || empty($partes['v1'])) {
            return false;
        }
        // IDs alfanuméricos entram em minúsculas no manifesto.
        $manifesto = '';
        if ($dataId !== '') {
            $manifesto .= 'id:' . (ctype_alnum($dataId) ? strtolower($dataId) : $dataId) . ';';
        }
        if ($xRequestId !== '') {
            $manifesto .= 'request-id:' . $xRequestId . ';';
        }
        $manifesto .= 'ts:' . $partes['ts'] . ';';

        return hash_equals(hash_hmac('sha256', $manifesto, $segredo), $partes['v1']);
    }

    private static function requisitar(string $metodo, string $caminho, ?array $corpo = null): array
    {
        $curl = curl_init(rtrim((string) cfg('mp_api_base'), '/') . $caminho);
        $headers = [
            'Authorization: Bearer ' . cfg('mp_access_token'),
            'Content-Type: application/json',
        ];
        if ($metodo === 'POST') {
            // Evita preferência duplicada se a mesma requisição for repetida.
            $headers[] = 'X-Idempotency-Key: ' . bin2hex(random_bytes(16));
        }
        curl_setopt_array($curl, [
            CURLOPT_CUSTOMREQUEST  => $metodo,
            CURLOPT_RETURNTRANSFER => true,
            CURLOPT_TIMEOUT        => 20,
            CURLOPT_HTTPHEADER     => $headers,
        ]);
        if ($corpo !== null) {
            curl_setopt($curl, CURLOPT_POSTFIELDS, json_encode($corpo, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES));
        }
        $resposta = curl_exec($curl);
        $status = (int) curl_getinfo($curl, CURLINFO_RESPONSE_CODE);
        $erro = curl_error($curl);
        curl_close($curl);

        if ($resposta === false) {
            throw new RuntimeException("Mercado Pago inacessível: $erro");
        }
        $dados = json_decode((string) $resposta, true);
        if ($status < 200 || $status >= 300 || !is_array($dados)) {
            throw new RuntimeException("Mercado Pago respondeu $status em $metodo $caminho: " . substr((string) $resposta, 0, 500));
        }
        return $dados;
    }
}
