<?xml version="1.0" encoding="utf-8"?>
<!-- Keeps the string entries of a .resx; typed entries need BinaryFormatter-era readers. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="xml" indent="yes" encoding="utf-8" />
  <xsl:template match="@*|node()">
    <xsl:copy><xsl:apply-templates select="@*|node()" /></xsl:copy>
  </xsl:template>
  <xsl:template match="data[@type or @mimetype]" />
  <xsl:template match="assembly" />
</xsl:stylesheet>
