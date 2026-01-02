using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using DotNetEnv;

namespace ExtractData
{
    internal class Program
    {
        #region Variáveis de Configuração

        public static string UserName { get; set; } = string.Empty;
        
        public static string Modelo { get; set; } = string.Empty;
        
        public static string ApiUrl { get; set; } = string.Empty;
        
        public static string ApiKey { get; set; } = string.Empty;

        #endregion

        static async Task Main(string[] args)
        {
            Env.Load();

            UserName = Environment.GetEnvironmentVariable("OPENROUTER_USERNAME") ?? "Extension Project";
            Modelo = Environment.GetEnvironmentVariable("OPENROUTER_MODEL") ?? "google/gemini-2.5-flash-image-preview:free";
            ApiUrl = Environment.GetEnvironmentVariable("OPENROUTER_APIURL") ?? "https://openrouter.ai/api/v1/chat/completions";
            ApiKey = Environment.GetEnvironmentVariable("OPENROUTER_APIKEY") ?? throw new Exception("OPENROUTER_APIKEY não definida.");

            Console.WriteLine("Inicializado com:");
            Console.WriteLine($"Modelo: {Modelo}");
            Console.WriteLine($"URL: {ApiUrl}");
            Console.WriteLine();

            // Extrair dados do RG
            List<string> imagens = new List<string>();
            imagens.Add("documento-falso.webp");

            Console.WriteLine("Processando documento...\n");
            var resultimg = await ExtrairDadosComImagensAsync(
                "Você é um especialista em OCR e extração de dados de documentos brasileiros. " +
                "Analise CUIDADOSAMENTE este documento RG brasileiro e extraia TODAS as informações visíveis. " +
                "Leia com atenção cada campo, principalmente o nome completo que está no verso do documento. " +
                "IMPORTANTE: Leia EXATAMENTE o que está escrito, sem inventar nomes.",
                imagens
            );
            
            if (resultimg != null)
            {
                // Extrair apenas o conteúdo da mensagem do assistente
                var content = resultimg["choices"]?[0]?["message"]?["content"]?.ToString();
                
                Console.WriteLine("=== DADOS EXTRAÍDOS ===");
                Console.WriteLine(content ?? "Nenhum dado extraído.");
                Console.WriteLine("=======================\n");
                
                Console.WriteLine("\n=== RESPOSTA COMPLETA DA API ===");
                Console.WriteLine(resultimg.ToString());
                Console.WriteLine("================================\n");
            }
            else
            {
                Console.WriteLine("Erro ao processar documento.");
            }
        }

        public static async Task<JObject?> ExtrairTextoComPromptAsync(string prompt)
        {
            var payload = new
            {
                model = Modelo,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                }
            };

            return await EnviarRequisicaoAsync(payload);
        }

        public static async Task<JObject?> ExtrairDadosComImagensAsync(string prompt, List<string> imagens)
        {
            var contentList = new List<object>();

            foreach (var item in imagens)
            {
                string base64 = Convert.ToBase64String(File.ReadAllBytes(item));
                contentList.Add(new
                {
                    type = "image_url",
                    image_url = new
                    {
                        url = $"data:image/jpeg;base64,{base64}"
                    }
                });
            }
            contentList.Add(new
            {
                type = "text",
                text = prompt + "\n\n" +
                       "Retorne APENAS um JSON válido com os seguintes campos:\n" +
                       "{\n" +
                       "  \"nome_completo\": \"\",\n" +
                       "  \"rg\": \"\",\n" +
                       "  \"cpf\": \"\",\n" +
                       "  \"data_nascimento\": \"\",\n" +
                       "  \"naturalidade\": \"\",\n" +
                       "  \"filiacao_mae\": \"\",\n" +
                       "  \"filiacao_pai\": \"\",\n" +
                       "  \"data_expedicao\": \"\"\n" +
                       "}\n\n" +
                       "IMPORTANTE: Leia EXATAMENTE o que está escrito no documento. Não invente informações."
            });

            var payload = new
            {
                model = Modelo,
                messages = new[]
                {
                    new { role = "user", content = contentList }
                }
            };

            return await EnviarRequisicaoAsync(payload);
        }

        public static async Task<JObject?> ExtrairDadosComPdfAsync(string prompt, string pdfPath)
        {
            if (!File.Exists(pdfPath))
                throw new FileNotFoundException("Arquivo PDF não encontrado.", pdfPath);

            var pdfBase64 = Convert.ToBase64String(File.ReadAllBytes(pdfPath));

            var contentList = new List<object>
    {
        new
        {
            type = "file_url",
            file_url = new
            {
                url = $"data:application/pdf;base64,{pdfBase64}"
            }
        },
        new
        {
            type = "text",
            text = prompt + "\n\nRetorne os dados no seguinte formato JSON:\n" +
                   "{ \"nome\": \"\", \"data_nascimento\": \"\", \"cpf\": \"\", \"numero_documento\": \"\" }"
        }
    };

            var payload = new
            {
                model = Modelo,
                messages = new[]
                {
            new { role = "user", content = contentList }
        }
            };

            return await EnviarRequisicaoAsync(payload);
        }


        private static async Task<JObject?> EnviarRequisicaoAsync(object payload)
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {ApiKey}");
            client.DefaultRequestHeaders.Add("X-Title", "ExtractDataApp");

            var json = JsonConvert.SerializeObject(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = client.PostAsync(ApiUrl, content).Result;
            var responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"Erro: {response.StatusCode} - {responseBody}");
                return null;
            }

            return JObject.Parse(responseBody);
        }
    }
}
