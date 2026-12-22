namespace BackendV2.DTOs
{
    // DTOs para la API de TOTVS Protheus

    /// <summary>
    /// Wrapper para la respuesta de productos de TOTVS
    /// </summary>
    public class TOTVSProductsResponse
    {
        public List<TOTVSProductDto>? ArProductosGet { get; set; }
    }

    /// <summary>
    /// Producto obtenido de la API de TOTVS (ArProductosGet)
    /// </summary>
    public class TOTVSProductDto
    {
        public string? B1_COD { get; set; }           // Código del producto
        public string? B1_CODCOCL { get; set; }       // Código cliente
        public string? B1_DESC { get; set; }          // Descripción
        public string? B1_SEGUM { get; set; }         // 2a unidad de medida
        public string? B1_UM { get; set; }            // Unidad de medida
        public string? B1_XCILIND { get; set; }       // Cilindro
        public string? B1_XCODCLI { get; set; }       // Código cliente (alternativo)
        public string? B1_XETMP { get; set; }         // ETMP
        public string? B1_XFAMILI { get; set; }       // Familia
        public decimal? B1_XGRAMMA { get; set; }      // Grammage
        public decimal? B1_XHEIGHT { get; set; }      // Altura
        public string? B1_XOBSNPS { get; set; }       // Observaciones SNPS
        public string? B1_XOBSOLE { get; set; }       // Obsoleto
        public string? B1_XREEMIT { get; set; }       // Reemplaza item
        public string? B1_XREFITE { get; set; }       // Referencia item
        public string? B1_XSCPSNP { get; set; }       // Tipo Alta SNP
        public decimal? B1_XWIDTH { get; set; }       // Ancho
        public string? FECHA_LIB { get; set; }        // Fecha liberación
        public string? FECHA_REG { get; set; }        // Fecha registro
        public string? LIB_APROB { get; set; }        // Liberación aprobada
    }

    /// <summary>
    /// Wrapper para la respuesta de clientes de TOTVS
    /// </summary>
    public class TOTVSCustomersResponse
    {
        public List<TOTVSCustomerDto>? ArClientesGet { get; set; }
    }

    /// <summary>
    /// Cliente obtenido de la API de TOTVS (ArClientesGet)
    /// </summary>
    public class TOTVSCustomerDto
    {
        public string? A1_BAIRRO { get; set; }        // Barrio
        public string? A1_CEP { get; set; }           // Código postal
        public string? A1_CGC { get; set; }           // CUIT/CUIL
        public string? A1_COD { get; set; }           // Código
        public string? A1_CONTATO { get; set; }       // Contacto
        public string? A1_EMAIL { get; set; }         // E-Mail
        public string? A1_END { get; set; }           // Dirección
        public string? A1_EST { get; set; }           // Provincia/Estado
        public string? A1_LOJA { get; set; }          // Tienda
        public string? A1_MUN { get; set; }           // Municipio
        public string? A1_NOME { get; set; }          // Nombre completo
        public string? A1_NREDUZ { get; set; }        // Nombre reducido/Fantasía
        public string? A1_PAIS { get; set; }          // País (código)
        public string? A1_TEL { get; set; }           // Teléfono
        public string? A1_VEND { get; set; }          // Vendedor
        public string? A1_XCODMET { get; set; }       // Código Metrics
        public int? A1_XMOEDA { get; set; }           // Moneda (numérico)
        public string? A1_XREFERE { get; set; }       // Referencia

        [System.Text.Json.Serialization.JsonPropertyName("FECHA_ALTA-MODI")]
        public string? FECHA_ALTA_MODI { get; set; }  // Fecha Alta/Modificación
    }

    /// <summary>
    /// Wrapper para la respuesta de pedidos de TOTVS
    /// </summary>
    public class TOTVSOrdersResponse
    {
        public List<TOTVSOrderDto>? ArPedidosGet { get; set; }
    }

    /// <summary>
    /// Pedido obtenido de la API de TOTVS (ArPedidosGet)
    /// Incluye cabecera (C5) e ítems (C6)
    /// </summary>
    public class TOTVSOrderDto
    {
        // Campos de cabecera (SC5)
        public string? C5_CLIENT { get; set; }        // Cliente entrega
        public string? C5_CLIENTE { get; set; }       // Cliente
        public string? C5_CONDPAG { get; set; }       // Condición de pago
        public string? C5_EMISSAO { get; set; }       // Fecha emisión
        public string? C5_FECENT { get; set; }        // Fecha entrega
        public string? C5_LOJACLI { get; set; }       // Tienda cliente
        public string? C5_LOJAENT { get; set; }       // Tienda entrega
        public string? C5_NUM { get; set; }           // Número de pedido
        public string? C5_PAISENT { get; set; }       // País entrega
        public string? C5_TABELA { get; set; }        // Tabla de precios
        public string? C5_TRANSP { get; set; }        // Transporte
        public decimal? C5_TXMOEDA { get; set; }      // Tasa de moneda (numérico)
        public string? C5_VEND1 { get; set; }         // Vendedor
        public string? C5_XBRRENT { get; set; }       // Barrio entrega
        public string? C5_XCPENTR { get; set; }       // CP entrega
        public string? C5_XDIRENT { get; set; }       // Dirección entrega
        public string? C5_XFECHOC { get; set; }       // Fecha OC cliente
        public string? C5_XMUNENT { get; set; }       // Municipio entrega
        public string? C5_XNOME { get; set; }         // Nombre cliente
        public string? C5_XOCCLI { get; set; }        // OC cliente
        public string? MONEDA { get; set; }           // Descripción moneda

        // Campos de items (SC6) - TOTVS devuelve una fila por item, mezclado con cabecera
        // Estos campos se usan al agrupar filas planas en estructura de orden + items
        public string? LINEA { get; set; }            // Número de línea (item)
        public string? C6_DESCRI { get; set; }        // Descripción item
        public string? C6_ENTREG { get; set; }        // Fecha entrega item
        public string? C6_PRODUTO { get; set; }       // Código producto
        public decimal? C6_QTDVEN { get; set; }       // Cantidad vendida
        public string? C6_UM { get; set; }            // Unidad de medida
        public decimal? C6_UNSVEN { get; set; }       // Cantidad 2a UM
        public decimal? C6_VALOR { get; set; }        // Valor total
        public string? C6_XCODCLI { get; set; }       // Código cliente
        public string? C6_XFECLI { get; set; }        // Fecha cliente
        public string? C6_XFEREEN { get; set; }       // Fecha real entrega
        public string? NUM_ORD_PROD { get; set; }     // Número orden producción

        // Ítems del pedido (SC6) - se llena al agrupar filas planas
        public decimal? C6_PRCVEN { get; set; }       // Precio unitario (para referencia)

        // Ítems del pedido (SC6) - se llena al agrupar filas planas
        [System.Text.Json.Serialization.JsonPropertyName("ITEM")]
        public List<TOTVSOrderItemDto>? ITEM { get; set; }

        // Alias alternativo por si TOTVS devuelve con otro nombre
        [System.Text.Json.Serialization.JsonPropertyName("C6")]
        public List<TOTVSOrderItemDto>? C6 
        { 
            get => ITEM; 
            set => ITEM = value; 
        }

        // Otro alias posible
        [System.Text.Json.Serialization.JsonPropertyName("items")]
        public List<TOTVSOrderItemDto>? items 
        { 
            get => ITEM; 
            set => ITEM = value; 
        }

        // Otro alias posible
        [System.Text.Json.Serialization.JsonPropertyName("ArPedidosDetGet")]
        public List<TOTVSOrderItemDto>? ArPedidosDetGet
        { 
            get => ITEM; 
            set => ITEM = value; 
        }
    }

    /// <summary>
    /// Item de pedido obtenido de la API de TOTVS
    /// </summary>
    public class TOTVSOrderItemDto
    {
        public string? C6_DESCRI { get; set; }        // Descripción
        public string? C6_ENTREG { get; set; }        // Fecha entrega
        public string? C6_PRODUTO { get; set; }       // Código producto
        public decimal? C6_QTDVEN { get; set; }       // Cantidad vendida (numérico)
        public string? C6_UM { get; set; }            // Unidad de medida
        public decimal? C6_UNSVEN { get; set; }       // Cantidad 2a UM (numérico)
        public decimal? C6_VALOR { get; set; }        // Valor total (numérico)
        public string? C6_XCODCLI { get; set; }       // Código cliente
        public string? C6_XFECLI { get; set; }        // Fecha cliente
        public string? C6_XFEREEN { get; set; }       // Fecha real entrega
        public string? LINEA { get; set; }            // Número de línea
        public string? NUM_ORD_PROD { get; set; }     // Número orden producción
    }

    /// <summary>
    /// Respuesta de autenticación OAuth2 de TOTVS
    /// </summary>
    public class TOTVSOAuthResponse
    {
        public string? access_token { get; set; }
        public string? token_type { get; set; }
        public int expires_in { get; set; }
        public string? refresh_token { get; set; }
    }
}
