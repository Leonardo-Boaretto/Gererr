<?php
declare(strict_types=1);

/**
 * Cliente mínimo do Checkout Integrado da InfinitePay, só com cURL.
 * Documentação: https://www.infinitepay.io/checkout-documentacao
 *
 * O webhook da InfinitePay não tem assinatura, então nada que chega nele é
 * aceito sem antes confirmar em /payment_check.
 */
final class InfinitePay
{
    /** Cria o link de pagamento do pedido e devolve a URL do checkout. */
    public static function criarLink(array $pedido): string
    {
        $corpo = [
            'handle'       => cfg('ip_handle'),
            'order_nsu'    => $pedido['token'],
            'items'        => [[
                'quantity'    => 1,
                'price'       => (int) $pedido['valor_centavos'],
                'description' => cfg('produto_nome') . ' - licença para 1 PC',
            ]],
            // A InfinitePay acrescenta order_nsu, slug e transaction_nsu a este endereço.
            'redirect_url' => url('obrigado.php'),
            'webhook'      => ['url' => url('api/webhook.php'), 'events' => ['paid']],
            'customer'     => ['email' => $pedido['email']],
        ];
        if (cfg('ip_api_key') !== '') {
            // Estas opções só valem com a API Key.
            $corpo['options'] = [
                'single_payment'          => true,  // o link não aceita um segundo pagamento
                'valid_until'             => date(DATE_ATOM, time() + 2 * 86400),
                'payment_methods_enabled' => ['credit_card', 'pix'],
                'require_delivery_address' => false,
            ];
        }

        $resposta = self::requisitar('/links', $corpo);
        $link = (string) ($resposta['url'] ?? '');
        if (!str_starts_with($link, 'https://')) {
            throw new RuntimeException('InfinitePay não devolveu a URL do link: ' . substr(json_encode($resposta), 0, 300));
        }
        return $link;
    }

    /**
     * Pergunta à InfinitePay se o pagamento existe e foi aprovado.
     * Devolve a resposta (success, paid, amount, paid_amount, capture_method...).
     * Quando os dados não batem, ela responde success/paid = false, não erro.
     */
    public static function confirmar(string $orderNsu, string $transactionNsu, string $slug): array
    {
        return self::requisitar('/payment_check', [
            'handle'          => cfg('ip_handle'),
            'order_nsu'       => $orderNsu,
            'transaction_nsu' => $transactionNsu,
            'slug'            => $slug,
        ]);
    }

    private static function requisitar(string $caminho, array $corpo): array
    {
        $headers = ['Content-Type: application/json', 'Accept: application/json'];
        if (cfg('ip_api_key') !== '') {
            $headers[] = 'X-Api-Key: ' . cfg('ip_api_key');
        }
        $curl = curl_init(rtrim((string) cfg('ip_api_base'), '/') . $caminho);
        curl_setopt_array($curl, [
            CURLOPT_POST           => true,
            CURLOPT_POSTFIELDS     => json_encode($corpo, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES),
            CURLOPT_RETURNTRANSFER => true,
            CURLOPT_TIMEOUT        => 20,
            CURLOPT_HTTPHEADER     => $headers,
        ]);
        $resposta = curl_exec($curl);
        $status = (int) curl_getinfo($curl, CURLINFO_RESPONSE_CODE);
        $erro = curl_error($curl);
        curl_close($curl);

        if ($resposta === false) {
            throw new RuntimeException("InfinitePay inacessível: $erro");
        }
        $dados = json_decode((string) $resposta, true);
        if ($status < 200 || $status >= 300 || !is_array($dados)) {
            throw new RuntimeException("InfinitePay respondeu $status em $caminho: " . substr((string) $resposta, 0, 500));
        }
        return $dados;
    }
}
