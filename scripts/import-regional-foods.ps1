param([string]$OutputDirectory = "LIFT/App_Data/Knowledge")
$ErrorActionPreference = 'Stop'
# Basaqr et al. 2025, Table 3, estimated mean of three recipes per dish.
# CC BY, https://doi.org/10.3389/fnut.2025.1658078
$rows = @'
id,name,alias,kcal,protein,carbs,fat
1,عريكة,Areekah,306.86,5.63,50.16,10.28
2,عصيدة جنوبية,Southern Aseedah,251.58,4.24,48.22,6.09
3,ساقو,Saqu,249.6,9.91,37.1,7.03
4,جمرية,Jamriyah,242.5,5.24,35.67,9.65
5,منسف شمال السعودية,Mansaf|منسف,239.86,12.27,16.25,13.25
6,مراصيع,Marasee,230.91,7.26,41.09,4.49
7,حنيني,Hininy,196.22,3.43,37.52,5.06
8,معصوب,Masoob,180.47,3.79,35.15,4.05
9,صيادية,Sayaddiyah,172.52,9.38,26.61,2.76
10,منتو,Mantu,160.7,6.29,21.36,5.35
11,مطبق,Mutabbaq,156.59,7.01,15.95,6.94
12,كبسة لحم,Meat Kabsah|كبسة|كبسه|kabsa|kabsah,137.41,7.28,15.56,4.97
13,رز حساوي,Hasawi Rice,134.96,7.08,16.97,4.45
14,كبيبة حائل,Kbebah Hail,127.08,5.01,18.01,4.07
15,شيش برك,Shish Barak,126.28,4.63,13.83,5.43
16,مدوس,Madoos,126.17,3.99,18.34,4.14
17,حنيذ,Haneeth,125.47,12.96,12.45,1.96
18,جريش,Jareesh,119.65,5.06,15.72,3.92
19,تمن,Temmn,117.71,5.71,14.67,4.03
20,رقش,Raqsh,115.59,7.17,5.9,7.19
21,سليق,Saleeq,111.81,6.51,11.08,4.32
22,كبسة دجاج,Chicken Kabsah|كبسة|كبسه|kabsa|kabsah,108.43,5.06,14.64,3.26
23,مندي,Mandi,104.27,5.42,11.15,3.9
24,ثريد,Tharid,99.47,5.83,9.24,4.53
25,مرقوق,Margoug,89.21,4.08,10.98,3.6
'@
$records = foreach ($row in ($rows | ConvertFrom-Csv)) {
    [ordered]@{ id="saudi2025-$($row.id)"; name=$row.name; aliases=@($row.alias.Split('|') + $row.name); kcalPer100g=[decimal]::Parse($row.kcal, [Globalization.CultureInfo]::InvariantCulture); proteinPer100g=[decimal]::Parse($row.protein, [Globalization.CultureInfo]::InvariantCulture); carbsPer100g=[decimal]::Parse($row.carbs, [Globalization.CultureInfo]::InvariantCulture); fatPer100g=[decimal]::Parse($row.fat, [Globalization.CultureInfo]::InvariantCulture) }
}
$null = New-Item -ItemType Directory -Force $OutputDirectory
ConvertTo-Json -InputObject @($records) -Depth 5 | Set-Content (Join-Path $OutputDirectory 'regional-foods.json') -Encoding utf8
