using System.Text;

namespace napas_payment.Services
{
    public class NapasQrService : INapasQrService
    {
        public QRDataResponse GenerateQrCode(QRDataRequest request)
        {
            return GenerateNapassQr(request);
        }

        public QRDataResponse GenerateNapassQr(QRDataRequest req)
        {
            try
            {
                var raw = GenerateEmvcoNapassQrRaw(req);
                return new QRDataResponse
                {
                    RawData = raw,
                    IsValid = true
                };
            }
            catch (Exception ex)
            {
                return new QRDataResponse
                {
                    RawData = string.Empty,
                    IsValid = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        private string GenerateEmvcoNapassQrRaw(QRDataRequest r)
        {
            var sb = new StringBuilder();

            void Add(string id, string val)
            {
                if (string.IsNullOrEmpty(val)) return;
                sb.Append(id);
                sb.Append(val.Length.ToString("D2"));
                sb.Append(val);
            }

            // Payload Format Indicator (Mandatory)
            Add("00", r.PayloadFormatIndicator ?? "02");

            // Point of Initiation Method (Optional)
            Add("01", r.PointOfInitiationMethod ?? "12");

            // Merchant Account Information (Mandatory for NAPAS)
            string merchantInfo = "";
            void AddSub(string id, string val)
            {
                if (string.IsNullOrEmpty(val)) return;
                merchantInfo += id + val.Length.ToString("D2") + val;
            }
            
            // NAPAS Bank Code (Required)
            AddSub("00", r.BankCode);
            
            // Account Number (Required)
            AddSub("01", r.AccountNumber);

            // Add Merchant Account Information
            Add("26", merchantInfo);

            // Merchant Category Code (Optional)
            Add("52", r.MerchantCategoryCode ?? "0000");

            // Transaction Currency (Mandatory)
            Add("53", r.TransactionCurrency ?? "704");

            // Transaction Amount (Optional)
            if (r.Amount.HasValue && r.Amount.Value > 0)
            {
                Add("54", r.Amount.Value.ToString("F2"));
            }

            // Country Code (Mandatory)
            Add("58", r.CountryCode ?? "VN");

            // Merchant Name (Optional)
            var merchantName = r.MerchantName ?? r.AccountName ?? "";
            Add("59", merchantName);

            // Merchant City (Optional)
            var merchantCity = r.MerchantCity ?? r.BankName ?? "";
            Add("60", merchantCity);

            // Additional Data Field Template (Optional)
            if (!string.IsNullOrEmpty(r.Description) || 
                !string.IsNullOrEmpty(r.Purpose) ||
                !string.IsNullOrEmpty(r.ReferenceLabel) ||
                !string.IsNullOrEmpty(r.CustomerLabel) ||
                !string.IsNullOrEmpty(r.TerminalLabel) ||
                !string.IsNullOrEmpty(r.AdditionalConsumerDataRequest))
            {
                string additionalData = "";
                void AddAdditional(string id, string val)
                {
                    if (string.IsNullOrEmpty(val)) return;
                    additionalData += id + val.Length.ToString("D2") + val;
                }
                
                AddAdditional("01", r.Description ?? ""); // Purpose/Description
                AddAdditional("02", r.Purpose ?? ""); // Purpose
                AddAdditional("03", r.ReferenceLabel ?? ""); // Reference Label
                AddAdditional("04", r.CustomerLabel ?? ""); // Customer Label
                AddAdditional("05", r.TerminalLabel ?? ""); // Terminal Label
                AddAdditional("06", r.AdditionalConsumerDataRequest ?? ""); // Additional Consumer Data Request
                
                Add("62", additionalData);
            }

            // Add custom fields if provided
            if (r.CustomFields != null && r.CustomFields.Count > 0)
            {
                foreach (var field in r.CustomFields)
                {
                    if (!string.IsNullOrEmpty(field.Key) && !string.IsNullOrEmpty(field.Value))
                    {
                        Add(field.Key, field.Value);
                    }
                }
            }

            // CRC will be calculated after all fields
            var partial = sb.ToString() + "6304";
            var crc = CRC16_CCITT(partial).ToUpper();
            sb.Append("63");
            sb.Append("04");
            sb.Append(crc);

            return sb.ToString();
        }

        // CRC16-CCITT calculation (EMVCo standard)
        private string CRC16_CCITT(string input)
        {
            ushort crc = 0xFFFF;
            foreach (byte b in Encoding.ASCII.GetBytes(input))
            {
                crc ^= (ushort)(b << 8);
                for (int i = 0; i < 8; i++)
                    crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
            }
            return crc.ToString("X4");
        }
    }
}