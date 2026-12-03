@description('Azure Region for CampusConnect Cloud Resources')
param location string = resourceGroup().location

@description('Environment suffix (dev or prod)')
param envName string = 'dev'

@secure()
param sqlAdminPassword string

@secure()
param jwtSigningKey string

var prefix = 'campusconnect-${envName}'

resource acr 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: replace('acr${prefix}', '-', '')
  location: location
  sku: { name: 'Basic' }
  properties: { adminUserEnabled: false }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: 'kv-${prefix}'
  location: location
  properties: {
    sku: { family: 'A', name: 'standard' }
    tenantId: subscription().tenantId
    enableRbacAuthorization: true
  }
}

resource appConfig 'Microsoft.AppConfiguration/configurationStores@2023-03-01' = {
  name: 'appcs-${prefix}'
  location: location
  sku: { name: 'Standard' }
}

resource serviceBus 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' = {
  name: 'sb-${prefix}'
  location: location
  sku: { name: 'Standard', tier: 'Standard' }
}

resource resultQueue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBus
  name: 'result-published'
}

resource redis 'Microsoft.Cache/redis@2023-08-01' = {
  name: 'redis-${prefix}'
  location: location
  properties: {
    sku: { name: 'Basic', family: 'C', capacity: 0 }
    enableNonSslPort: false
  }
}

resource sqlServer 'Microsoft.Sql/servers@2023-05-01-preview' = {
  name: 'sql-${prefix}'
  location: location
  properties: {
    administratorLogin: 'ccadmin'
    administratorLoginPassword: sqlAdminPassword
  }
}

resource kvJwtSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'Jwt--SigningKey'
  properties: { value: jwtSigningKey }
}

resource apim 'Microsoft.ApiManagement/service@2023-05-01-preview' = {
  name: 'apim-${prefix}'
  location: location
  sku: { name: 'Consumption', capacity: 0 }
  properties: {
    publisherEmail: 'admin@campusconnect.edu'
    publisherName: 'CampusConnect College'
  }
}

output acrLoginServer string = acr.properties.loginServer
output keyVaultUri string = keyVault.properties.vaultUri
output appConfigEndpoint string = appConfig.properties.endpoint
