param(
    [string]$ResourceGroup = "rg-campusconnect-dev",
    [string]$Location = "centralindia",
    [string]$Environment = "dev"
)

az group create --name $ResourceGroup --location $Location
az deployment group create `
    --resource-group $ResourceGroup `
    --template-file infra/main.bicep `
    --parameters envName=$Environment

# Enable OnlineFeePayment feature flag in Azure App Configuration
az appconfig feature set --name "appcs-campusconnect-$Environment" --feature OnlineFeePayment --yes
az appconfig feature enable --name "appcs-campusconnect-$Environment" --feature OnlineFeePayment --yes
az appconfig kv set --name "appcs-campusconnect-$Environment" --key "CampusConnect:AcademicTerm" --value "Fall 2026" --yes
