package cn.sky.hadoop;

import org.junit.Assert;
import org.junit.Test;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.DataInputStream;
import java.io.DataOutputStream;

public class TemperatureTest {

    @Test
    public void writableRoundTripKeepsAllThreeValues() throws Exception {
        Temperature original = new Temperature(167.0, -89.0, 61.166666666666664);
        ByteArrayOutputStream bytes = new ByteArrayOutputStream();
        original.write(new DataOutputStream(bytes));

        Temperature restored = new Temperature();
        restored.readFields(new DataInputStream(new ByteArrayInputStream(bytes.toByteArray())));

        Assert.assertEquals(original.getMaxTemperature(), restored.getMaxTemperature(), 0.0);
        Assert.assertEquals(original.getMinTemperature(), restored.getMinTemperature(), 0.0);
        Assert.assertEquals(original.getAvgTemperature(), restored.getAvgTemperature(), 0.0);
        Assert.assertEquals("167.0\t-89.0\t61.166666666666664", restored.toString());
    }

    @Test
    public void defaultConstructorSupportsHadoopDeserialization() {
        Temperature empty = new Temperature();
        Assert.assertEquals(0.0, empty.getMaxTemperature(), 0.0);
        Assert.assertEquals(0.0, empty.getMinTemperature(), 0.0);
        Assert.assertEquals(0.0, empty.getAvgTemperature(), 0.0);
    }
}
